import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { fetchRecentResults, fetchUserStatistics, saveRaceResult } from './raceResultsApi';
import { NETWORK_ERROR_MESSAGE } from './apiErrors';
import { jsonResponse } from '../test/http';

describe('raceResultsApi', () => {
    const fetchMock = vi.fn();

    beforeEach(() => {
        fetchMock.mockReset();
        vi.stubGlobal('fetch', fetchMock);
    });

    afterEach(() => {
        vi.unstubAllGlobals();
    });

    describe('saveRaceResult', () => {
        const result = {
            codeSnippetId: 'snippet-1',
            completionTime: '00:00:12.3400000',
            typingSpeed: 85,
            accuracy: 92,
            mistakes: 3
        };

        it('posts the result with the bearer token for a signed-in player', async () => {
            fetchMock.mockResolvedValue(jsonResponse({ id: 'result-1' }, { status: 201 }));

            const saved = await saveRaceResult('jwt', result);

            expect(saved).toEqual({ id: 'result-1' });
            const [url, options] = fetchMock.mock.calls[0];
            expect(url).toBe('/api/raceresults');
            expect(options.method).toBe('POST');
            expect(options.headers).toEqual({
                'Content-Type': 'application/json',
                Authorization: 'Bearer jwt'
            });
            expect(JSON.parse(options.body)).toEqual(result);
        });

        it('posts without an Authorization header for a guest', async () => {
            fetchMock.mockResolvedValue(jsonResponse({ id: 'result-2' }, { status: 201 }));

            await saveRaceResult(null, result);

            const [, options] = fetchMock.mock.calls[0];
            expect(options.headers).toEqual({ 'Content-Type': 'application/json' });
        });

        it('keeps the status so an expired session can be told apart', async () => {
            fetchMock.mockResolvedValue(jsonResponse({}, { status: 401 }));

            await expect(saveRaceResult('expired', result)).rejects.toMatchObject({
                message: 'Failed to save result',
                status: 401
            });
        });

        it('throws the network message when the server cannot be reached', async () => {
            fetchMock.mockRejectedValue(new TypeError('Failed to fetch'));

            await expect(saveRaceResult('jwt', result)).rejects.toThrow(NETWORK_ERROR_MESSAGE);
        });
    });

    describe('fetchRecentResults', () => {
        it('asks for 10 results by default', async () => {
            fetchMock.mockResolvedValue(jsonResponse([]));

            await fetchRecentResults('jwt');

            expect(fetchMock).toHaveBeenCalledWith('/api/raceresults/recent?count=10', {
                headers: { Authorization: 'Bearer jwt' }
            });
        });

        it('passes a custom count', async () => {
            fetchMock.mockResolvedValue(jsonResponse([]));

            await fetchRecentResults('jwt', 25);

            expect(fetchMock.mock.calls[0][0]).toBe('/api/raceresults/recent?count=25');
        });
    });

    describe('fetchUserStatistics', () => {
        it('encodes the user id in the URL', async () => {
            fetchMock.mockResolvedValue(jsonResponse({ totalRaces: 4 }));

            const statistics = await fetchUserStatistics('a b/c');

            expect(statistics).toEqual({ totalRaces: 4 });
            expect(fetchMock.mock.calls[0][0]).toBe('/api/users/a%20b%2Fc/statistics');
        });

        it('uses the statistics fallback message', async () => {
            fetchMock.mockResolvedValue(jsonResponse({}, { status: 404 }));

            await expect(fetchUserStatistics('u1')).rejects.toThrow('Failed to load statistics');
        });
    });
});
