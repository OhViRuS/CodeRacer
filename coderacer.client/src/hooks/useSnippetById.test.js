import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { act, cleanup, renderHook, waitFor } from '@testing-library/react';
import { fetchCodeSnippetById } from '../api/codeSnippetsApi';
import useSnippetById from './useSnippetById';

vi.mock('../api/codeSnippetsApi', () => ({
    fetchCodeSnippetById: vi.fn()
}));

describe('useSnippetById', () => {
    const snippet = {
        id: 'snippet-1',
        codeText: 'const x = 1;'
    };

    beforeEach(() => {
        fetchCodeSnippetById.mockReset();
    });

    afterEach(() => {
        cleanup();
    });

    it('does not fetch when no snippet ID is provided', () => {
        const { result } = renderHook(() => useSnippetById(null));

        expect(fetchCodeSnippetById).not.toHaveBeenCalled();
        expect(result.current.snippet).toBeNull();
        expect(result.current.error).toBeNull();
        expect(result.current.isLoading).toBe(false);
    });

    it('returns a loading state while fetching', () => {
        fetchCodeSnippetById.mockReturnValue(new Promise(() => { }));

        const { result } = renderHook(() =>
            useSnippetById('snippet-1')
        );

        expect(result.current.isLoading).toBe(true);
        expect(result.current.snippet).toBeNull();
        expect(result.current.error).toBeNull();
        expect(fetchCodeSnippetById).toHaveBeenCalledWith('snippet-1');
    });

    it('returns the fetched snippet', async () => {
        fetchCodeSnippetById.mockResolvedValue(snippet);

        const { result } = renderHook(() =>
            useSnippetById('snippet-1')
        );

        await waitFor(() => {
            expect(result.current.snippet).toEqual(snippet);
        });

        expect(result.current.isLoading).toBe(false);
        expect(result.current.error).toBeNull();
    });

    it('returns an error when fetching fails', async () => {
        fetchCodeSnippetById.mockRejectedValue(
            new Error('Snippet not found')
        );

        const { result } = renderHook(() =>
            useSnippetById('snippet-1')
        );

        await waitFor(() => {
            expect(result.current.error).toBe('Snippet not found');
        });

        expect(result.current.snippet).toBeNull();
        expect(result.current.isLoading).toBe(false);
    });

    it('fetches a new snippet when the ID changes', async () => {
        const secondSnippet = {
            id: 'snippet-2',
            codeText: 'const y = 2;'
        };

        fetchCodeSnippetById
            .mockResolvedValueOnce(snippet)
            .mockResolvedValueOnce(secondSnippet);

        const { result, rerender } = renderHook(
            ({ snippetId }) => useSnippetById(snippetId),
            { initialProps: { snippetId: 'snippet-1' } }
        );

        await waitFor(() => {
            expect(result.current.snippet).toEqual(snippet);
        });

        rerender({ snippetId: 'snippet-2' });

        expect(result.current.snippet).toBeNull();
        expect(result.current.isLoading).toBe(true);

        await waitFor(() => {
            expect(result.current.snippet).toEqual(secondSnippet);
        });

        expect(fetchCodeSnippetById).toHaveBeenCalledTimes(2);
        expect(fetchCodeSnippetById).toHaveBeenLastCalledWith('snippet-2');
        expect(result.current.isLoading).toBe(false);
    });

    it('clears the state when the snippet ID is removed', async () => {
        fetchCodeSnippetById.mockResolvedValue(snippet);

        const { result, rerender } = renderHook(
            ({ snippetId }) => useSnippetById(snippetId),
            { initialProps: { snippetId: 'snippet-1' } }
        );

        await waitFor(() => {
            expect(result.current.snippet).toEqual(snippet);
        });

        rerender({ snippetId: null });

        expect(result.current.snippet).toBeNull();
        expect(result.current.error).toBeNull();
        expect(result.current.isLoading).toBe(false);
        expect(fetchCodeSnippetById).toHaveBeenCalledTimes(1);
    });

    it('ignores stale responses when the snippet ID changes', async () => {
        let resolveFirst;

        const secondSnippet = {
            id: 'snippet-2',
            codeText: 'const y = 2;'
        };

        fetchCodeSnippetById
            .mockReturnValueOnce(
                new Promise(resolve => {
                    resolveFirst = resolve;
                })
            )
            .mockResolvedValueOnce(secondSnippet);

        const { result, rerender } = renderHook(
            ({ snippetId }) => useSnippetById(snippetId),
            { initialProps: { snippetId: 'snippet-1' } }
        );

        rerender({ snippetId: 'snippet-2' });

        await waitFor(() => {
            expect(result.current.snippet).toEqual(secondSnippet);
        });

        await act(async () => {
            resolveFirst(snippet);
        });

        expect(result.current.snippet).toEqual(secondSnippet);
        expect(result.current.error).toBeNull();
        expect(result.current.isLoading).toBe(false);
    });
});
