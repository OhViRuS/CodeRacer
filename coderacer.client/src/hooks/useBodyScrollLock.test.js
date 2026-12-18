import { renderHook } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import useBodyScrollLock from './useBodyScrollLock';

describe('useBodyScrollLock', () => {
    afterEach(() => {
        document.body.style.overflow = '';
        document.body.style.paddingRight = '';
        vi.restoreAllMocks();
    });

    it('stops the page from scrolling while locked and restores it afterwards', () => {
        document.body.style.overflow = 'auto';

        const { unmount } = renderHook(() => useBodyScrollLock(true));
        expect(document.body.style.overflow).toBe('hidden');

        unmount();
        expect(document.body.style.overflow).toBe('auto');
    });

    it('keeps the scrollbar width as padding so the page does not shift', () => {
        vi.spyOn(document.documentElement, 'clientWidth', 'get').mockReturnValue(
            window.innerWidth - 15
        );

        const { unmount } = renderHook(() => useBodyScrollLock(true));
        expect(document.body.style.paddingRight).toBe('15px');

        unmount();
        expect(document.body.style.paddingRight).toBe('');
    });

    it('does nothing while not locked', () => {
        renderHook(() => useBodyScrollLock(false));

        expect(document.body.style.overflow).toBe('');
    });

    it('unlocks when the lock is switched off', () => {
        const { rerender } = renderHook(({ locked }) => useBodyScrollLock(locked), {
            initialProps: { locked: true }
        });

        rerender({ locked: false });

        expect(document.body.style.overflow).toBe('');
    });
});
