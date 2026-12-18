import { act, renderHook } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import useLobby from './useLobby';
import { createFakeHubConnection } from '../test/fakeHubConnection';

// useLobby talks to the real raceHubApi functions, which only call connection.invoke,
// so the fake connection checks the hub method names and arguments end to end.

const room = {
    id: 'ABC123',
    hostUserName: 'ana',
    players: [{ connectionId: 'c1', userName: 'ana' }]
};

async function renderInLobby() {
    const connection = createFakeHubConnection();
    connection.invoke.mockResolvedValue(room);
    const hook = renderHook(() => useLobby(connection));

    await act(async () => {
        await hook.result.current.createLobby('ana');
    });

    connection.invoke.mockReset();
    return { connection, ...hook };
}

function hubError(message) {
    return new Error(
        `An unexpected error occurred invoking 'JoinLobby' on the server. HubException: ${message}`
    );
}

describe('useLobby', () => {
    it('creates a lobby and becomes its member', async () => {
        const connection = createFakeHubConnection();
        connection.invoke.mockResolvedValue(room);
        const { result } = renderHook(() => useLobby(connection));

        let created;
        await act(async () => {
            created = await result.current.createLobby('ana');
        });

        expect(created).toBe(true);
        expect(connection.invoke).toHaveBeenCalledWith('CreateLobby', 'ana');
        expect(result.current.lobby).toEqual(room);
        expect(result.current.error).toBeNull();
    });

    it('joins a lobby by its id', async () => {
        const connection = createFakeHubConnection();
        connection.invoke.mockResolvedValue(room);
        const { result } = renderHook(() => useLobby(connection));

        let joined;
        await act(async () => {
            joined = await result.current.joinLobby('ABC123', 'ben');
        });

        expect(joined).toBe(true);
        expect(connection.invoke).toHaveBeenCalledWith('JoinLobby', 'ABC123', 'ben');
        expect(result.current.lobby).toEqual(room);
    });

    it('shows only the server part of a HubException message', async () => {
        const connection = createFakeHubConnection();
        connection.invoke.mockRejectedValue(hubError('Lobby is full.'));
        const { result } = renderHook(() => useLobby(connection));

        let joined;
        await act(async () => {
            joined = await result.current.joinLobby('ABC123', 'ben');
        });

        expect(joined).toBe(false);
        expect(result.current.error).toBe('Lobby is full.');
        expect(result.current.lobby).toBeNull();
    });

    it('uses a fallback message when the error has none', async () => {
        const connection = createFakeHubConnection();
        connection.invoke.mockRejectedValue(new Error(''));
        const { result } = renderHook(() => useLobby(connection));

        await act(async () => {
            await result.current.createLobby('ana');
        });

        expect(result.current.error).toBe('Failed to create lobby.');
    });

    it.each(['createLobby', 'joinLobby'])(
        '%s explains that the race server is not connected',
        async action => {
            const { result } = renderHook(() => useLobby(null));

            let succeeded;
            await act(async () => {
                succeeded = await result.current[action]('ABC123', 'ana');
            });

            expect(succeeded).toBe(false);
            expect(result.current.error).toBe('Not connected to the race server.');
        }
    );

    it('clears an error', async () => {
        const connection = createFakeHubConnection();
        connection.invoke.mockRejectedValue(hubError('Lobby not found.'));
        const { result } = renderHook(() => useLobby(connection));
        await act(async () => {
            await result.current.joinLobby('NOPE00', 'ana');
        });

        act(() => result.current.clearError());

        expect(result.current.error).toBeNull();
    });

    it('applies lobby updates for the lobby it is in', async () => {
        const { connection, result } = await renderInLobby();
        const updated = {
            ...room,
            players: [...room.players, { connectionId: 'c2', userName: 'ben' }]
        };

        act(() => connection.emit('LobbyUpdated', { id: 'OTHER1', players: [] }));
        expect(result.current.lobby).toEqual(room);

        act(() => connection.emit('LobbyUpdated', updated));
        expect(result.current.lobby).toEqual(updated);
    });

    it('shows the new lobby state when another player leaves', async () => {
        const { connection, result } = await renderInLobby();
        const afterLeave = { ...room, hostUserName: 'ben', players: [] };

        act(() =>
            connection.emit('PlayerLeft', { lobby: afterLeave, player: { userName: 'ana' } })
        );

        expect(result.current.lobby).toEqual(afterLeave);
    });

    it('drops the lobby when the host closes it', async () => {
        const { connection, result } = await renderInLobby();

        act(() => connection.emit('LobbyClosed', 'OTHER1'));
        expect(result.current.lobby).toEqual(room);

        act(() => connection.emit('LobbyClosed', 'ABC123'));
        expect(result.current.lobby).toBeNull();
    });

    it('closes its own lobby', async () => {
        const { connection, result } = await renderInLobby();
        connection.invoke.mockResolvedValue(undefined);

        await act(async () => {
            await result.current.closeLobby();
        });

        expect(connection.invoke).toHaveBeenCalledWith('CloseLobby', 'ABC123');
        expect(result.current.lobby).toBeNull();
    });

    it('stays in the lobby and shows an error when closing fails', async () => {
        const { connection, result } = await renderInLobby();
        connection.invoke.mockRejectedValue(new Error('HubException: Only the host can close.'));

        await act(async () => {
            await result.current.closeLobby();
        });

        expect(result.current.lobby).toEqual(room);
        expect(result.current.error).toBe('Only the host can close.');
    });

    it('leaves the lobby', async () => {
        const { connection, result } = await renderInLobby();
        connection.invoke.mockResolvedValue(undefined);

        let left;
        await act(async () => {
            left = await result.current.leaveLobby();
        });

        expect(left).toBe(true);
        expect(connection.invoke).toHaveBeenCalledWith('LeaveLobby');
        expect(result.current.lobby).toBeNull();
    });

    it('stays in the lobby when leaving fails', async () => {
        const { connection, result } = await renderInLobby();
        connection.invoke.mockRejectedValue(new Error('Connection lost'));

        let left;
        await act(async () => {
            left = await result.current.leaveLobby();
        });

        expect(left).toBe(false);
        expect(result.current.lobby).toEqual(room);
        expect(result.current.error).toBe('Connection lost');
    });

    it('starts the game with the chosen snippet', async () => {
        const { connection, result } = await renderInLobby();
        connection.invoke.mockResolvedValue(undefined);

        let started;
        await act(async () => {
            started = await result.current.startGame('snippet-1');
        });

        expect(started).toBe(true);
        expect(connection.invoke).toHaveBeenCalledWith('StartGame', 'ABC123', 'snippet-1');
    });

    it('keeps the lobby and shows why the game could not start', async () => {
        const { connection, result } = await renderInLobby();
        connection.invoke.mockRejectedValue(
            new Error('HubException: Only the host can start the race.')
        );

        let started;
        await act(async () => {
            started = await result.current.startGame('snippet-1');
        });

        expect(started).toBe(false);
        expect(result.current.lobby).toEqual(room);
        expect(result.current.error).toBe('Only the host can start the race.');
    });

    it.each(['closeLobby', 'leaveLobby', 'startGame'])(
        '%s does nothing outside a lobby',
        async action => {
            const connection = createFakeHubConnection();
            const { result } = renderHook(() => useLobby(connection));

            await act(async () => {
                await result.current[action]('snippet-1');
            });

            expect(connection.invoke).not.toHaveBeenCalled();
        }
    );

    it('forgets the lobby when the connection is replaced', async () => {
        const connection = createFakeHubConnection();
        connection.invoke.mockResolvedValue(room);
        const { result, rerender } = renderHook(({ current }) => useLobby(current), {
            initialProps: { current: connection }
        });
        await act(async () => {
            await result.current.createLobby('ana');
        });

        rerender({ current: createFakeHubConnection() });

        expect(result.current.lobby).toBeNull();
        expect(connection.handlerCount('LobbyUpdated')).toBe(0);
    });

    it.each(['leaveLobby', 'closeLobby'])(
        'a failed %s does not bring back a lobby the server closed meanwhile',
        async action => {
            const { connection, result } = await renderInLobby();
            let rejectRequest;
            connection.invoke.mockReturnValue(
                new Promise((_, reject) => {
                    rejectRequest = reject;
                })
            );

            let pending;
            act(() => {
                pending = result.current[action]();
            });
            act(() => connection.emit('LobbyClosed', 'ABC123'));
            await act(async () => {
                rejectRequest(new Error('Connection lost'));
                await pending;
            });

            expect(result.current.lobby).toBeNull();
            expect(result.current.error).toBe('Connection lost');
        }
    );
});
