import { act, renderHook, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import useCodeSnippet from './useCodeSnippet';
import { fetchCodeSnippet } from '../api/codeSnippetsApi';

vi.mock('../api/codeSnippetsApi', () => ({
    fetchCodeSnippet: vi.fn()
}));

const pythonEasy = { id: 'py-1', codeText: 'print(1)' };
const pythonHard = { id: 'py-2', codeText: 'class A: pass' };

describe('useCodeSnippet', () => {
    beforeEach(() => {
        fetchCodeSnippet.mockReset();
    });

    it('waits for a language before loading anything', () => {
        const { result } = renderHook(() => useCodeSnippet(null));

        expect(result.current.loading).toBe(false);
        expect(result.current.snippet).toBeNull();
        expect(fetchCodeSnippet).not.toHaveBeenCalled();
    });

    it('loads a snippet for the selected filters', async () => {
        fetchCodeSnippet.mockResolvedValue(pythonEasy);

        const { result } = renderHook(() => useCodeSnippet('Python', 'Easy', 'Loops'));

        expect(result.current.loading).toBe(true);
        await waitFor(() => expect(result.current.loading).toBe(false));
        expect(result.current.snippet).toEqual(pythonEasy);
        expect(fetchCodeSnippet).toHaveBeenCalledWith('Python', 'Easy', 'Loops');
    });

    it('keeps the same snippet when the host switches back to earlier filters', async () => {
        fetchCodeSnippet.mockResolvedValueOnce(pythonEasy).mockResolvedValueOnce(pythonHard);

        const { result, rerender } = renderHook(
            ({ difficulty }) => useCodeSnippet('Python', difficulty),
            { initialProps: { difficulty: 'Easy' } }
        );
        await waitFor(() => expect(result.current.snippet).toEqual(pythonEasy));

        rerender({ difficulty: 'Hard' });
        await waitFor(() => expect(result.current.snippet).toEqual(pythonHard));

        rerender({ difficulty: 'Easy' });
        await waitFor(() => expect(result.current.snippet).toEqual(pythonEasy));
        expect(fetchCodeSnippet).toHaveBeenCalledTimes(2);
    });

    it('shows the error when loading fails', async () => {
        fetchCodeSnippet.mockRejectedValue(
            new Error('No code snippets available for the selected filters')
        );

        const { result } = renderHook(() => useCodeSnippet('Cpp', 'Hard'));

        await waitFor(() => expect(result.current.loading).toBe(false));
        expect(result.current.error).toBe('No code snippets available for the selected filters');
        expect(result.current.snippet).toBeNull();
    });

    it('loads again on retry after a failure, without caching the failure', async () => {
        fetchCodeSnippet
            .mockRejectedValueOnce(new Error('Failed to load code snippet'))
            .mockResolvedValueOnce(pythonEasy);

        const { result } = renderHook(() => useCodeSnippet('Python'));
        await waitFor(() => expect(result.current.error).not.toBeNull());

        act(() => result.current.retry());
        expect(result.current.loading).toBe(true);
        expect(result.current.error).toBeNull();

        await waitFor(() => expect(result.current.snippet).toEqual(pythonEasy));
        expect(fetchCodeSnippet).toHaveBeenCalledTimes(2);
    });

    it('ignores a slow response for filters that are no longer selected', async () => {
        let resolveFirst;
        fetchCodeSnippet
            .mockImplementationOnce(
                () =>
                    new Promise(resolve => {
                        resolveFirst = resolve;
                    })
            )
            .mockResolvedValueOnce(pythonHard);

        const { result, rerender } = renderHook(
            ({ difficulty }) => useCodeSnippet('Python', difficulty),
            { initialProps: { difficulty: 'Easy' } }
        );

        rerender({ difficulty: 'Hard' });
        await waitFor(() => expect(result.current.snippet).toEqual(pythonHard));

        await act(async () => {
            resolveFirst(pythonEasy);
        });

        expect(result.current.snippet).toEqual(pythonHard);
    });
});
