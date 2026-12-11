import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { fetchCodeSnippetById } from './codeSnippetsApi';
import { NETWORK_ERROR_MESSAGE } from './apiErrors';

describe('fetchCodeSnippetById', () => {
    const fetchMock = vi.fn();

    beforeEach(() => {
        fetchMock.mockReset();
        vi.stubGlobal('fetch', fetchMock);
    });

    afterEach(() => {
        vi.unstubAllGlobals();
    });

    it('fetches the snippet by its ID', async () => {
        const snippet = {
            id: 'snippet-1',
            codeText: 'print("Hello")',
            language: 'Python',
            difficulty: 'Easy'
        };

        fetchMock.mockResolvedValue({
            ok: true,
            json: async () => snippet
        });

        const result = await fetchCodeSnippetById('snippet-1');

        expect(fetchMock).toHaveBeenCalledWith(
            '/api/codesnippets/snippet-1'
        );

        expect(result).toEqual(snippet);
    });

    it('encodes the snippet ID in the request URL', async () => {
        fetchMock.mockResolvedValue({
            ok: true,
            json: async () => ({
                id: 'snippet/1',
                codeText: 'print("Hello")'
            })
        });

        await fetchCodeSnippetById('snippet/1');

        expect(fetchMock).toHaveBeenCalledWith(
            '/api/codesnippets/snippet%2F1'
        );
    });

    it('shows an appropriate error when the snippet no longer exists', async () => {
        fetchMock.mockResolvedValue({
            ok: false,
            status: 404
        });

        await expect(fetchCodeSnippetById('snippet-1'))
            .rejects.toThrow(
                'Recommended code snippet is no longer available'
            );
    });

    it('rejects unsuccessful server responses', async () => {
        fetchMock.mockResolvedValue({
            ok: false,
            status: 500
        });

        await expect(fetchCodeSnippetById('snippet-1'))
            .rejects.toThrow('Failed to load code snippet');
    });

    it.each([
        null,
        {},
        { codeText: 'print("Hello")' },
        { id: 'snippet-1' },
        { id: 'snippet-1', codeText: 123 },
        { id: 'snippet-1', codeText: '' }
    ])('rejects invalid snippet data: %j', async (data) => {
        fetchMock.mockResolvedValue({
            ok: true,
            json: async () => data
        });

        await expect(fetchCodeSnippetById('snippet-1'))
            .rejects.toThrow('Invalid code snippet response');
    });

    it('returns a consistent error message for network failures', async () => {
        fetchMock.mockRejectedValue(new TypeError('Failed to fetch'));

        await expect(fetchCodeSnippetById('snippet-1'))
            .rejects.toThrow(NETWORK_ERROR_MESSAGE);
    });
});
