import { act, renderHook } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import useRaceEvents from './useRaceEvents';
import { createFakeHubConnection } from '../test/fakeHubConnection';

function gameStartedEvent(lobbyId = 'ABC123') {
    return {
        lobby: {
            id: lobbyId,
            players: [
                { connectionId: 'c1', progressPercentage: 0, wpm: 0, isFinished: false },
                { connectionId: 'c2', progressPercentage: 0, wpm: 0, isFinished: false }
            ]
        },
        snippet: { id: 'snippet-1', codeText: 'int x = 1;' }
    };
}

describe('useRaceEvents', () => {
    it('has no race before the server starts one', () => {
        const connection = createFakeHubConnection();
        const { result } = renderHook(() => useRaceEvents(connection));

        expect(result.current.gameStarted).toBeNull();
        expect(result.current.gameFinished).toBeNull();
        expect(result.current.playerProgress).toEqual({});
        expect(result.current.raceVersion).toBe(0);
    });

    it('does nothing without a connection', () => {
        const { result } = renderHook(() => useRaceEvents(null));

        expect(result.current.gameStarted).toBeNull();
    });

    it('starts a race and sets every player to their starting progress', () => {
        const connection = createFakeHubConnection();
        const { result } = renderHook(() => useRaceEvents(connection));
        const started = gameStartedEvent();

        act(() => connection.emit('GameStarted', started));

        expect(result.current.gameStarted).toBe(started);
        expect(result.current.raceVersion).toBe(1);
        expect(Object.keys(result.current.playerProgress)).toEqual(['c1', 'c2']);
        expect(result.current.playerProgress.c1).toEqual({
            connectionId: 'c1',
            progressPercentage: 0,
            wpm: 0,
            isFinished: false
        });
    });

    it('counts each new race on the same connection', () => {
        const connection = createFakeHubConnection();
        const { result } = renderHook(() => useRaceEvents(connection));

        act(() => connection.emit('GameStarted', gameStartedEvent()));
        act(() => connection.emit('GameStarted', gameStartedEvent()));

        expect(result.current.raceVersion).toBe(2);
    });

    it('updates one player without touching the others', () => {
        const connection = createFakeHubConnection();
        const { result } = renderHook(() => useRaceEvents(connection));
        act(() => connection.emit('GameStarted', gameStartedEvent()));

        const progress = { connectionId: 'c2', progressPercentage: 40, wpm: 55, isFinished: false };
        act(() => connection.emit('PlayerProgressUpdated', progress));

        expect(result.current.playerProgress.c2).toEqual(progress);
        expect(result.current.playerProgress.c1.progressPercentage).toBe(0);
    });

    it('ignores progress that arrives before a race has started', () => {
        const connection = createFakeHubConnection();
        const { result } = renderHook(() => useRaceEvents(connection));

        act(() =>
            connection.emit('PlayerProgressUpdated', {
                connectionId: 'c1',
                progressPercentage: 50
            })
        );

        expect(result.current.playerProgress).toEqual({});
    });

    it('marks the race finished only for the lobby that is racing', () => {
        const connection = createFakeHubConnection();
        const { result } = renderHook(() => useRaceEvents(connection));
        act(() => connection.emit('GameStarted', gameStartedEvent('ABC123')));

        act(() => connection.emit('GameFinished', { id: 'OTHER1' }));
        expect(result.current.gameFinished).toBeNull();

        const finished = { id: 'ABC123', players: [] };
        act(() => connection.emit('GameFinished', finished));
        expect(result.current.gameFinished).toBe(finished);
    });

    it('ends the race when its lobby is closed', () => {
        const connection = createFakeHubConnection();
        const { result } = renderHook(() => useRaceEvents(connection));
        act(() => connection.emit('GameStarted', gameStartedEvent('ABC123')));

        act(() => connection.emit('LobbyClosed', 'OTHER1'));
        expect(result.current.gameStarted).not.toBeNull();

        act(() => connection.emit('LobbyClosed', 'ABC123'));
        expect(result.current.gameStarted).toBeNull();
        expect(result.current.playerProgress).toEqual({});
    });

    it('clears the race when the player leaves the results screen', () => {
        const connection = createFakeHubConnection();
        const { result } = renderHook(() => useRaceEvents(connection));
        act(() => connection.emit('GameStarted', gameStartedEvent()));

        act(() => result.current.clearGameStarted());

        expect(result.current.gameStarted).toBeNull();
        expect(result.current.gameFinished).toBeNull();
    });

    it('forgets the old race when the connection is replaced', () => {
        const first = createFakeHubConnection();
        const second = createFakeHubConnection();
        const { result, rerender } = renderHook(({ connection }) => useRaceEvents(connection), {
            initialProps: { connection: first }
        });
        act(() => first.emit('GameStarted', gameStartedEvent()));

        rerender({ connection: second });

        expect(result.current.gameStarted).toBeNull();
        expect(result.current.raceVersion).toBe(0);
        expect(first.handlerCount('GameStarted')).toBe(0);
        expect(second.handlerCount('GameStarted')).toBe(1);
    });

    it('removes its handlers on unmount', () => {
        const connection = createFakeHubConnection();
        const { unmount } = renderHook(() => useRaceEvents(connection));

        unmount();

        for (const eventName of [
            'GameStarted',
            'PlayerProgressUpdated',
            'GameFinished',
            'LobbyClosed'
        ]) {
            expect(connection.handlerCount(eventName)).toBe(0);
        }
    });
});
