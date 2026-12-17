import { act, renderHook, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import useSaveRaceResult from './useSaveRaceResult';
import { saveRaceResult } from '../api/raceResultsApi';
import { toTimeSpanString } from '../utils/timeFormat';

vi.mock('../api/raceResultsApi', () => ({
    saveRaceResult: vi.fn()
}));

function httpError(status, message = `HTTP ${status}`) {
    const error = new Error(message);
    error.status = status;
    return error;
}

const finishedRace = {
    isCompleted: true,
    snippetId: 'snippet-1',
    elapsedTime: 12.34,
    wpm: 85,
    accuracy: 92,
    mistakes: 3,
    token: 'jwt'
};

function renderSave(overrides = {}) {
    const onSessionExpired = vi.fn();
    const onResultSaved = vi.fn();
    const props = { ...finishedRace, onSessionExpired, onResultSaved, ...overrides };

    const hook = renderHook(currentProps => useSaveRaceResult(currentProps), {
        initialProps: props
    });

    return { ...hook, props, onSessionExpired, onResultSaved };
}

describe('useSaveRaceResult', () => {
    beforeEach(() => {
        saveRaceResult.mockReset();
    });

    it('stays idle and saves nothing while the race is still running', () => {
        const { result } = renderSave({ isCompleted: false });

        expect(result.current.status).toBe('idle');
        expect(saveRaceResult).not.toHaveBeenCalled();
    });

    it('skips saving when there is no snippet id (imported code)', () => {
        const { result } = renderSave({ snippetId: null });

        expect(result.current.status).toBe('skipped');
        expect(saveRaceResult).not.toHaveBeenCalled();
    });

    it('saves a signed-in result once and reports it', async () => {
        saveRaceResult.mockResolvedValue({ id: 'result-1' });

        const { result, onResultSaved } = renderSave();

        expect(result.current.status).toBe('saving');
        await waitFor(() => expect(result.current.status).toBe('saved'));

        expect(saveRaceResult).toHaveBeenCalledTimes(1);
        expect(saveRaceResult).toHaveBeenCalledWith('jwt', {
            codeSnippetId: 'snippet-1',
            completionTime: toTimeSpanString(12.34),
            typingSpeed: 85,
            accuracy: 92,
            mistakes: 3
        });
        expect(onResultSaved).toHaveBeenCalledTimes(1);
    });

    it('saves a guest result without a token and does not refresh recommendations', async () => {
        saveRaceResult.mockResolvedValue({});

        const { result, onResultSaved } = renderSave({ token: null });

        await waitFor(() => expect(result.current.status).toBe('guest'));
        expect(saveRaceResult).toHaveBeenCalledWith(null, expect.any(Object));
        expect(onResultSaved).not.toHaveBeenCalled();
    });

    it('caps the speed and mistakes at the limits the server accepts', async () => {
        saveRaceResult.mockResolvedValue({});

        renderSave({ wpm: 812.5, mistakes: 25000 });

        await waitFor(() => expect(saveRaceResult).toHaveBeenCalled());
        expect(saveRaceResult.mock.calls[0][1]).toMatchObject({
            typingSpeed: 500,
            mistakes: 10000
        });
    });

    it('does not save again when the component re-renders', async () => {
        saveRaceResult.mockResolvedValue({});

        const { result, rerender, props } = renderSave();
        await waitFor(() => expect(result.current.status).toBe('saved'));

        rerender({ ...props, elapsedTime: 12.35 });

        expect(saveRaceResult).toHaveBeenCalledTimes(1);
    });

    it('ends an expired session and saves the result as a guest instead', async () => {
        saveRaceResult
            .mockRejectedValueOnce(httpError(401))
            .mockResolvedValueOnce({ id: 'guest-result' });

        const { result, onSessionExpired, onResultSaved } = renderSave();

        await waitFor(() => expect(result.current.status).toBe('guest'));
        expect(result.current.sessionExpired).toBe(true);
        expect(onSessionExpired).toHaveBeenCalledTimes(1);
        expect(saveRaceResult).toHaveBeenNthCalledWith(2, null, expect.any(Object));
        expect(onResultSaved).not.toHaveBeenCalled();
    });

    it('does not end the session when the token changed while the request was running', async () => {
        let rejectFirstSave;
        saveRaceResult
            .mockImplementationOnce(
                () =>
                    new Promise((_, reject) => {
                        rejectFirstSave = reject;
                    })
            )
            .mockResolvedValueOnce({});

        const { result, rerender, props, onSessionExpired } = renderSave();

        // The player signs in as someone else before the old token's 401 arrives.
        rerender({ ...props, token: 'new-jwt' });
        await act(async () => {
            rejectFirstSave(httpError(401));
        });

        await waitFor(() => expect(result.current.status).toBe('guest'));
        expect(onSessionExpired).not.toHaveBeenCalled();
        expect(result.current.sessionExpired).toBe(false);
    });

    it('reports a failure when the guest fallback also fails', async () => {
        saveRaceResult
            .mockRejectedValueOnce(httpError(401))
            .mockRejectedValueOnce(httpError(503, 'Server error, try again later'));

        const { result } = renderSave();

        await waitFor(() => expect(result.current.status).toBe('failed'));
        expect(result.current.message).toBe('Server error, try again later');
        expect(result.current.canRetry).toBe(true);
    });

    it.each([
        ['a network error', undefined, true],
        ['a server error', 500, true],
        ['a timeout', 408, true],
        ['rate limiting', 429, true],
        ['a validation error', 400, false]
    ])(
        'lets the player retry after %s only when it may be temporary',
        async (_case, status, canRetry) => {
            const error = new Error('Save failed');
            error.status = status;
            saveRaceResult.mockRejectedValue(error);

            const { result } = renderSave();

            await waitFor(() => expect(result.current.status).toBe('failed'));
            expect(result.current.message).toBe('Save failed');
            expect(result.current.canRetry).toBe(canRetry);
        }
    );

    it('sends the result again on retry', async () => {
        saveRaceResult
            .mockRejectedValueOnce(httpError(500))
            .mockResolvedValueOnce({ id: 'result-1' });

        const { result } = renderSave();
        await waitFor(() => expect(result.current.status).toBe('failed'));

        act(() => {
            result.current.retry();
        });

        await waitFor(() => expect(result.current.status).toBe('saved'));
        expect(saveRaceResult).toHaveBeenCalledTimes(2);
    });

    it('can save the next race after reset', async () => {
        saveRaceResult.mockResolvedValue({});

        const { result, rerender, props } = renderSave();
        await waitFor(() => expect(result.current.status).toBe('saved'));

        act(() => {
            result.current.reset();
        });
        rerender({ ...props, isCompleted: false });
        expect(result.current.status).toBe('idle');

        rerender({ ...props, snippetId: 'snippet-2' });
        await waitFor(() => expect(saveRaceResult).toHaveBeenCalledTimes(2));
        expect(saveRaceResult.mock.calls[1][1].codeSnippetId).toBe('snippet-2');
    });

    it('still saves after the player leaves, but leaves the session alone', async () => {
        let rejectSave;
        saveRaceResult
            .mockImplementationOnce(
                () =>
                    new Promise((_, reject) => {
                        rejectSave = reject;
                    })
            )
            .mockResolvedValueOnce({});

        const { unmount, onSessionExpired } = renderSave();
        unmount();

        await act(async () => {
            rejectSave(httpError(401));
        });

        // The result is not lost: it is saved as a guest even though the challenge is gone.
        await waitFor(() => expect(saveRaceResult).toHaveBeenCalledTimes(2));
        expect(onSessionExpired).not.toHaveBeenCalled();
    });

    it('refreshes recommendations even when the save finishes after leaving', async () => {
        let resolveSave;
        saveRaceResult.mockImplementationOnce(
            () =>
                new Promise(resolve => {
                    resolveSave = resolve;
                })
        );

        const { unmount, onResultSaved } = renderSave();
        unmount();

        await act(async () => {
            resolveSave({});
        });

        expect(onResultSaved).toHaveBeenCalledTimes(1);
    });
});
