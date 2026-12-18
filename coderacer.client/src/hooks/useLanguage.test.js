import { act, renderHook } from '@testing-library/react';
import { beforeEach, describe, expect, it } from 'vitest';
import useLanguage from './useLanguage';
import { STORAGE_KEYS } from '../utils/storage';

describe('useLanguage', () => {
    beforeEach(() => {
        localStorage.clear();
    });

    it('starts with no language when none was chosen before', () => {
        const { result } = renderHook(() => useLanguage());

        expect(result.current.selectedLanguage).toBeNull();
    });

    it('remembers the language chosen in an earlier visit', () => {
        localStorage.setItem(STORAGE_KEYS.LANGUAGE, 'CSharp');

        const { result } = renderHook(() => useLanguage());

        expect(result.current.selectedLanguage).toBe('CSharp');
    });

    it('saves a newly selected language', () => {
        const { result } = renderHook(() => useLanguage());

        act(() => result.current.selectLanguage('Python'));

        expect(result.current.selectedLanguage).toBe('Python');
        expect(localStorage.getItem(STORAGE_KEYS.LANGUAGE)).toBe('Python');
    });
});
