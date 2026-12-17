import { act, renderHook, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import useLobbyInvite from './useLobbyInvite';

function createBaseOptions(overrides = {}) {
    return {
        lobby: null,
        user: null,
        isSessionLoading: false,
        isAuthenticating: false,
        isRaceConnected: true,
        joinLobby: vi.fn().mockResolvedValue(true),
        clearError: vi.fn(),
        ...overrides
    };
}

describe('useLobbyInvite', () => {
    afterEach(() => {
        window.history.replaceState(null, '', '/');
        vi.restoreAllMocks();
    });

    it('auto-joins a signed-in user and clears the invite URL on success', async () => {
        window.history.replaceState(null, '', '/?lobby=ROOM42');
        const joinLobby = vi.fn().mockResolvedValue(true);

        const { result } = renderHook(() =>
            useLobbyInvite(
                createBaseOptions({
                    user: { id: 1, userName: 'Jonas' },
                    joinLobby
                })
            )
        );

        await waitFor(() => {
            expect(joinLobby).toHaveBeenCalledWith('ROOM42', 'Jonas');
            expect(result.current.invitedLobbyId).toBeNull();
        });
        expect(window.location.search).toBe('');
    });

    it('preserves invite state and URL on auto-join failure until retry succeeds or cancel runs', async () => {
        window.history.replaceState(null, '', '/?lobby=ROOM42');
        const joinLobby = vi.fn().mockResolvedValueOnce(false).mockResolvedValueOnce(true);
        const clearError = vi.fn();

        const { result } = renderHook(() =>
            useLobbyInvite(
                createBaseOptions({
                    user: { id: 1, userName: 'Jonas' },
                    joinLobby,
                    clearError
                })
            )
        );

        await waitFor(() => {
            expect(result.current.isInviteJoinFailed).toBe(true);
        });
        expect(result.current.invitedLobbyId).toBe('ROOM42');
        expect(window.location.search).toBe('?lobby=ROOM42');

        act(() => {
            result.current.retryInviteJoin();
        });

        expect(clearError).toHaveBeenCalledTimes(1);
        await waitFor(() => {
            expect(joinLobby).toHaveBeenCalledTimes(2);
            expect(result.current.invitedLobbyId).toBeNull();
        });
        expect(window.location.search).toBe('');
    });

    it('prompts a guest, keeps the invite when dismissed without error, and auto-joins after login', async () => {
        window.history.replaceState(null, '', '/?lobby=ROOM42');
        const joinLobby = vi.fn().mockResolvedValue(true);

        const { result, rerender } = renderHook(props => useLobbyInvite(props), {
            initialProps: createBaseOptions({ joinLobby })
        });

        expect(result.current.shouldPromptGuestInvite).toBe(true);

        act(() => {
            result.current.dismissGuestInvitePrompt(false);
        });

        expect(result.current.shouldPromptGuestInvite).toBe(false);
        expect(result.current.invitedLobbyId).toBe('ROOM42');

        rerender(
            createBaseOptions({
                user: { id: 7, userName: 'LoggedIn' },
                joinLobby
            })
        );

        await waitFor(() => {
            expect(joinLobby).toHaveBeenCalledWith('ROOM42', 'LoggedIn');
        });
        expect(window.location.search).toBe('');
    });

    it('scopes copied invite link feedback to the lobby whose link was copied', async () => {
        const writeText = vi.fn().mockResolvedValue(undefined);
        Object.defineProperty(navigator, 'clipboard', {
            configurable: true,
            value: { writeText }
        });

        const { result, rerender } = renderHook(props => useLobbyInvite(props), {
            initialProps: createBaseOptions({ lobby: { id: 'ROOM1' } })
        });

        await act(async () => {
            await result.current.copyInviteLink('ROOM1');
        });

        expect(writeText).toHaveBeenCalledWith(`${window.location.origin}/?lobby=ROOM1`);
        expect(result.current.isLinkCopied).toBe(true);

        rerender(createBaseOptions({ lobby: { id: 'ROOM2' } }));
        expect(result.current.isLinkCopied).toBe(false);
    });
});
