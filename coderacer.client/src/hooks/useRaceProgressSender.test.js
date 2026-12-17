import { act, renderHook } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import useRaceProgressSender, { PROGRESS_THROTTLE_MS } from './useRaceProgressSender';
import { updateProgress } from '../api/raceHubApi';

vi.mock('../api/raceHubApi', () => ({ updateProgress: vi.fn() }));

const connection = { connectionId: 'me' };

describe('useRaceProgressSender', () => {
    beforeEach(() => {
        vi.useFakeTimers();
        updateProgress.mockReset();
        updateProgress.mockResolvedValue(undefined);
    });

    afterEach(() => {
        vi.useRealTimers();
    });

    it('sends at most one update per interval, with the latest text', () => {
        const { result } = renderHook(() => useRaceProgressSender(connection, 'abcde'));

        result.current('a');
        result.current('ab');
        result.current('abc');
        expect(updateProgress).not.toHaveBeenCalled();

        act(() => vi.advanceTimersByTime(PROGRESS_THROTTLE_MS));

        expect(updateProgress).toHaveBeenCalledTimes(1);
        expect(updateProgress).toHaveBeenCalledWith(connection, 'abc');
    });

    it('starts a new interval after the previous update went out', () => {
        const { result } = renderHook(() => useRaceProgressSender(connection, 'abcde'));

        result.current('a');
        act(() => vi.advanceTimersByTime(PROGRESS_THROTTLE_MS));
        result.current('ab');
        act(() => vi.advanceTimersByTime(PROGRESS_THROTTLE_MS));

        expect(updateProgress.mock.calls.map(call => call[1])).toEqual(['a', 'ab']);
    });

    it('sends the finished text immediately and drops the waiting update', () => {
        const { result } = renderHook(() => useRaceProgressSender(connection, 'abcde'));

        result.current('abc');
        result.current('abcde');
        act(() => vi.advanceTimersByTime(PROGRESS_THROTTLE_MS * 3));

        expect(updateProgress).toHaveBeenCalledTimes(1);
        expect(updateProgress).toHaveBeenCalledWith(connection, 'abcde');
    });

    it('does nothing without a connection', () => {
        const { result } = renderHook(() => useRaceProgressSender(null, 'abcde'));

        result.current('abcde');
        act(() => vi.advanceTimersByTime(PROGRESS_THROTTLE_MS));

        expect(updateProgress).not.toHaveBeenCalled();
    });

    it('ignores a failed update', async () => {
        updateProgress.mockRejectedValue(new Error('Connection lost'));
        const { result } = renderHook(() => useRaceProgressSender(connection, 'abcde'));

        expect(() => result.current('abcde')).not.toThrow();
        await act(async () => {});
    });

    it('cancels a waiting update when the challenge closes', () => {
        const { result, unmount } = renderHook(() => useRaceProgressSender(connection, 'abcde'));

        result.current('ab');
        unmount();
        act(() => vi.advanceTimersByTime(PROGRESS_THROTTLE_MS));

        expect(updateProgress).not.toHaveBeenCalled();
    });
});
