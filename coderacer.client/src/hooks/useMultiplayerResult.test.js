import { act, renderHook } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import useMultiplayerResult, { SAVE_FALLBACK_MS } from './useMultiplayerResult';

const players = [
    { connectionId: 'me', userName: 'ana', progressPercentage: 0, wpm: 0, isFinished: false },
    { connectionId: 'c2', userName: 'ben', progressPercentage: 0, wpm: 0, isFinished: false }
];

function renderResult(overrides = {}) {
    const props = {
        isMultiplayer: true,
        players,
        playerProgress: {},
        finishedLobby: null,
        connectionId: 'me',
        isCompleted: false,
        localWpm: 30,
        ...overrides
    };

    const hook = renderHook(current => useMultiplayerResult(current), { initialProps: props });
    return { ...hook, props };
}

const confirmedFinish = {
    me: { connectionId: 'me', progressPercentage: 100, wpm: 41.6, isFinished: true }
};

describe('useMultiplayerResult', () => {
    beforeEach(() => {
        vi.useFakeTimers();
    });

    afterEach(() => {
        vi.useRealTimers();
    });

    it('is ready to save as soon as a single-player challenge is completed', () => {
        const { result } = renderResult({ isMultiplayer: false, isCompleted: true });

        expect(result.current.isReadyToSave).toBe(true);
        expect(result.current.displayedWpm).toBe(30);
    });

    it('orders the standings by live progress', () => {
        const { result } = renderResult({
            playerProgress: { c2: { connectionId: 'c2', progressPercentage: 50 } }
        });

        expect(result.current.standings.map(player => player.userName)).toEqual(['ben', 'ana']);
    });

    it('waits for the server to confirm the finish, then uses its rounded WPM', () => {
        const { result, rerender, props } = renderResult({ isCompleted: true });
        expect(result.current.isReadyToSave).toBe(false);

        rerender({ ...props, playerProgress: confirmedFinish });

        expect(result.current.isReadyToSave).toBe(true);
        expect(result.current.displayedWpm).toBe(42);
    });

    it('saves with the own WPM if the server has not confirmed in time', () => {
        const { result } = renderResult({ isCompleted: true });

        act(() => vi.advanceTimersByTime(SAVE_FALLBACK_MS - 1));
        expect(result.current.isReadyToSave).toBe(false);

        act(() => vi.advanceTimersByTime(1));
        expect(result.current.isReadyToSave).toBe(true);
        expect(result.current.displayedWpm).toBe(30);
    });

    it('keeps the own WPM when the confirmation arrives after the fallback', () => {
        const { result, rerender, props } = renderResult({ isCompleted: true });
        act(() => vi.advanceTimersByTime(SAVE_FALLBACK_MS));

        rerender({ ...props, playerProgress: confirmedFinish });

        // The saved number and the shown number must stay the same.
        expect(result.current.displayedWpm).toBe(30);
    });

    it('starts the fallback again after a reset', () => {
        const { result } = renderResult({ isCompleted: true });
        act(() => vi.advanceTimersByTime(SAVE_FALLBACK_MS));

        act(() => result.current.resetSaveFallback());

        expect(result.current.isReadyToSave).toBe(false);
    });

    it('uses the final lobby for the standings once everyone finished', () => {
        const { result } = renderResult({
            isCompleted: true,
            finishedLobby: {
                players: [
                    { ...players[1], isFinished: true, finishedAt: '2026-01-01T10:00:03Z' },
                    { ...players[0], isFinished: true, finishedAt: '2026-01-01T10:00:05Z', wpm: 25 }
                ]
            }
        });

        expect(result.current.standings.map(player => player.userName)).toEqual(['ben', 'ana']);
        expect(result.current.displayedWpm).toBe(25);
    });
});
