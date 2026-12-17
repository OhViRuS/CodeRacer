import { renderHook, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import useChallengeSnippet from './useChallengeSnippet';
import { fetchCodeSnippet } from '../api/codeSnippetsApi';

vi.mock('../api/codeSnippetsApi', () => ({ fetchCodeSnippet: vi.fn() }));

const fetched = { id: 'fetched', codeText: 'print(1)' };

describe('useChallengeSnippet', () => {
    beforeEach(() => {
        fetchCodeSnippet.mockReset();
        fetchCodeSnippet.mockResolvedValue(fetched);
    });

    it('prefers the multiplayer snippet, then the imported one, then a given one', () => {
        const multiplayerSnippet = { id: 'race', codeText: 'race()' };
        const codeSnippet = { id: 'given', codeText: 'given()' };

        const race = renderHook(() =>
            useChallengeSnippet({
                multiplayerSnippet,
                importedSnippet: { code: 'imported()' },
                codeSnippet
            })
        );
        expect(race.result.current.snippet).toBe(multiplayerSnippet);

        const imported = renderHook(() =>
            useChallengeSnippet({ importedSnippet: { code: 'imported()' }, codeSnippet })
        );
        expect(imported.result.current.snippet).toEqual({ codeText: 'imported()' });

        const given = renderHook(() => useChallengeSnippet({ codeSnippet }));
        expect(given.result.current.snippet).toBe(codeSnippet);

        expect(fetchCodeSnippet).not.toHaveBeenCalled();
    });

    it('loads a snippet for the filters when none is given', async () => {
        const { result } = renderHook(() =>
            useChallengeSnippet({ language: 'Python', difficulty: 'Easy', topic: 'Loops' })
        );

        expect(result.current.snippet).toBeNull();
        await waitFor(() => expect(result.current.snippet).toBe(fetched));
        expect(fetchCodeSnippet).toHaveBeenCalledWith('Python', 'Easy', 'Loops');
    });

    it('returns the loading error', async () => {
        fetchCodeSnippet.mockRejectedValue(new Error('No code snippets available'));

        const { result } = renderHook(() => useChallengeSnippet({ language: 'Cpp' }));

        await waitFor(() => expect(result.current.error).toBe('No code snippets available'));
        expect(result.current.snippet).toBeNull();
    });
});
