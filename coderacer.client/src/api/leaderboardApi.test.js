import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { fetchLeaderboard } from './leaderboardApi';
import { NETWORK_ERROR_MESSAGE } from './apiErrors';
import { jsonResponse } from '../test/http';

describe('fetchLeaderboard', () => {
    const fetchMock = vi.fn();

    beforeEach(() => {
        fetchMock.mockReset();
        vi.stubGlobal('fetch', fetchMock);
    });

    afterEach(() => {
        vi.unstubAllGlobals();
    });

    function requestedParams() {
        const url = new URL(fetchMock.mock.calls[0][0], 'http://localhost');
        expect(url.pathname).toBe('/api/leaderboard');
        return Object.fromEntries(url.searchParams);
    }

    it('uses the default filters when called without options', async () => {
        fetchMock.mockResolvedValue(jsonResponse([]));

        await fetchLeaderboard();

        expect(requestedParams()).toEqual({
            sortBy: 'TypingSpeed',
            language: 'Python',
            difficulty: 'Easy',
            limit: '10'
        });
    });

    it('adds topic and snippet filters only when they are given', async () => {
        fetchMock.mockResolvedValue(jsonResponse([]));

        await fetchLeaderboard({
            sortBy: 'Accuracy',
            language: 'CSharp',
            difficulty: 'Hard',
            topic: 'Loops',
            snippetId: 'snippet-1',
            limit: 5
        });

        expect(requestedParams()).toEqual({
            sortBy: 'Accuracy',
            language: 'CSharp',
            difficulty: 'Hard',
            topic: 'Loops',
            snippetId: 'snippet-1',
            limit: '5'
        });
    });

    it('leaves out filters that are set to null', async () => {
        fetchMock.mockResolvedValue(jsonResponse([]));

        await fetchLeaderboard({ language: null, difficulty: null });

        expect(requestedParams()).toEqual({ sortBy: 'TypingSpeed', limit: '10' });
    });

    it('returns the leaderboard rows', async () => {
        const rows = [{ rank: 1, userName: 'ana', typingSpeed: 90 }];
        fetchMock.mockResolvedValue(jsonResponse(rows));

        await expect(fetchLeaderboard()).resolves.toEqual(rows);
    });

    it('throws the server message for a bad request', async () => {
        fetchMock.mockResolvedValue(
            jsonResponse({ message: 'Unsupported sort order' }, { status: 400 })
        );

        await expect(fetchLeaderboard({ sortBy: 'Nope' })).rejects.toThrow(
            'Unsupported sort order'
        );
    });

    it('throws the network message when the server cannot be reached', async () => {
        fetchMock.mockRejectedValue(new TypeError('Failed to fetch'));

        await expect(fetchLeaderboard()).rejects.toThrow(NETWORK_ERROR_MESSAGE);
    });
});
