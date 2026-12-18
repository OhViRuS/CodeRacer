import { describe, expect, it } from 'vitest';
import { mergePlayerProgress, sortStandings } from './raceStandings';

const ana = { connectionId: 'a', userName: 'ana', progressPercentage: 0, wpm: 0 };
const ben = { connectionId: 'b', userName: 'ben', progressPercentage: 0, wpm: 0 };

describe('mergePlayerProgress', () => {
    it('adds each player their latest live progress', () => {
        const merged = mergePlayerProgress(
            [ana, ben],
            { b: { connectionId: 'b', progressPercentage: 40, wpm: 50 } },
            false
        );

        expect(merged[0]).toBe(ana);
        expect(merged[1]).toEqual({ ...ben, progressPercentage: 40, wpm: 50 });
    });

    it('keeps the final figures once the race has finished', () => {
        const finalPlayers = [{ ...ana, progressPercentage: 100 }];

        const merged = mergePlayerProgress(
            finalPlayers,
            { a: { connectionId: 'a', progressPercentage: 10 } },
            true
        );

        expect(merged).toBe(finalPlayers);
    });
});

describe('sortStandings', () => {
    it('puts finished players first, in the order they finished', () => {
        const players = [
            { userName: 'slow', progressPercentage: 90 },
            { userName: 'second', progressPercentage: 100, finishedAt: '2026-01-01T10:00:09Z' },
            { userName: 'first', progressPercentage: 100, finishedAt: '2026-01-01T10:00:04Z' }
        ];

        expect(sortStandings(players).map(player => player.userName)).toEqual([
            'first',
            'second',
            'slow'
        ]);
    });

    it('orders unfinished players by progress and does not change the input', () => {
        const players = [
            { userName: 'behind', progressPercentage: 20 },
            { userName: 'ahead', progressPercentage: 70 }
        ];

        const sorted = sortStandings(players);

        expect(sorted.map(player => player.userName)).toEqual(['ahead', 'behind']);
        expect(players[0].userName).toBe('behind');
    });
});
