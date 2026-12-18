import { act, renderHook, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import useImportedChallenge from './useImportedChallenge';
import useRecommendedChallenge from './useRecommendedChallenge';
import { fetchCodeSnippetById } from '../api/codeSnippetsApi';

vi.mock('../api/codeSnippetsApi', () => ({ fetchCodeSnippetById: vi.fn() }));

describe('useImportedChallenge', () => {
    const snippets = [{ code: 'one()' }, { code: 'two()' }];

    it('is inactive until a file is started', () => {
        const { result } = renderHook(() => useImportedChallenge());

        expect(result.current.isActive).toBe(false);
        expect(result.current.currentSnippet).toBeNull();
        expect(result.current.hasNextSnippet).toBe(false);
    });

    it('walks through the imported snippets', () => {
        const { result } = renderHook(() => useImportedChallenge());

        act(() => result.current.start('Python', snippets));
        expect(result.current.isActive).toBe(true);
        expect(result.current.language).toBe('Python');
        expect(result.current.currentSnippet).toBe(snippets[0]);
        expect(result.current.hasNextSnippet).toBe(true);

        act(() => result.current.next());
        expect(result.current.currentSnippet).toBe(snippets[1]);
        expect(result.current.hasNextSnippet).toBe(false);
    });

    it('starts again from the first snippet and forgets everything on exit', () => {
        const { result } = renderHook(() => useImportedChallenge());
        act(() => result.current.start('Python', snippets));
        act(() => result.current.next());

        act(() => result.current.start('Cpp', snippets));
        expect(result.current.currentSnippet).toBe(snippets[0]);

        act(() => result.current.exit());
        expect(result.current.isActive).toBe(false);
        expect(result.current.currentSnippet).toBeNull();
    });
});

describe('useRecommendedChallenge', () => {
    beforeEach(() => {
        fetchCodeSnippetById.mockReset();
    });

    it('loads the chosen snippet and can be left again', async () => {
        const snippet = { id: 'snippet-1', codeText: 'abc' };
        fetchCodeSnippetById.mockResolvedValue(snippet);
        const { result } = renderHook(() => useRecommendedChallenge());

        expect(result.current.isActive).toBe(false);

        act(() => result.current.start('snippet-1'));
        expect(result.current.isActive).toBe(true);
        expect(result.current.isLoading).toBe(true);
        await waitFor(() => expect(result.current.snippet).toEqual(snippet));
        expect(fetchCodeSnippetById).toHaveBeenCalledWith('snippet-1');

        act(() => result.current.exit());
        expect(result.current.isActive).toBe(false);
        expect(result.current.snippet).toBeNull();
    });

    it('returns the error when the snippet is gone', async () => {
        fetchCodeSnippetById.mockRejectedValue(
            new Error('Recommended code snippet is no longer available')
        );
        const { result } = renderHook(() => useRecommendedChallenge());

        act(() => result.current.start('deleted'));

        await waitFor(() =>
            expect(result.current.error).toBe('Recommended code snippet is no longer available')
        );
        expect(result.current.isLoading).toBe(false);
    });
});
