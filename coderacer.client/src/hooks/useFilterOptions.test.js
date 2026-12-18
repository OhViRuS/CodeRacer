import { act, renderHook, waitFor } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import useFilterOptions from './useFilterOptions';

describe('useFilterOptions', () => {
    it('loads the options', async () => {
        const { result } = renderHook(() =>
            useFilterOptions(() => Promise.resolve(['Easy', 'Hard']), [])
        );

        await waitFor(() => expect(result.current.options).toEqual(['Easy', 'Hard']));
        expect(result.current.error).toBeNull();
    });

    it('returns the error and keeps no options when loading fails', async () => {
        const { result } = renderHook(() =>
            useFilterOptions(() => Promise.reject(new Error('Failed to load topics')), [])
        );

        await waitFor(() => expect(result.current.error).toBe('Failed to load topics'));
        expect(result.current.options).toEqual([]);
    });

    it('loads again only when a dependency changes, ignoring stale answers', async () => {
        let resolvePython;
        const load = vi
            .fn()
            .mockImplementationOnce(
                () =>
                    new Promise(resolve => {
                        resolvePython = resolve;
                    })
            )
            .mockResolvedValueOnce(['Pointers']);

        const { result, rerender } = renderHook(
            ({ language }) => useFilterOptions(() => load(language), [language]),
            { initialProps: { language: 'Python' } }
        );

        rerender({ language: 'Python' });
        expect(load).toHaveBeenCalledTimes(1);

        rerender({ language: 'Cpp' });
        await waitFor(() => expect(result.current.options).toEqual(['Pointers']));

        await act(async () => resolvePython(['Loops']));
        expect(result.current.options).toEqual(['Pointers']);
        expect(load).toHaveBeenLastCalledWith('Cpp');
    });

    it('hides the previous options while new ones load and after a failed load', async () => {
        let rejectCpp;
        const load = vi
            .fn()
            .mockResolvedValueOnce(['Loops'])
            .mockImplementationOnce(
                () =>
                    new Promise((_, reject) => {
                        rejectCpp = reject;
                    })
            );

        const { result, rerender } = renderHook(
            ({ language }) => useFilterOptions(() => load(language), [language]),
            { initialProps: { language: 'Python' } }
        );
        await waitFor(() => expect(result.current.options).toEqual(['Loops']));

        rerender({ language: 'Cpp' });
        expect(result.current.options).toEqual([]);

        await act(async () => rejectCpp(new Error('Failed to load topics')));
        expect(result.current.options).toEqual([]);
        expect(result.current.error).toBe('Failed to load topics');
    });
});
