import { fireEvent, render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { fetchMyProfile } from '../api/profileApi';
import ProfilePanel from './ProfilePanel';

vi.mock('../api/profileApi', () => ({
    fetchMyProfile: vi.fn()
}));

describe('ProfilePanel', () => {
    afterEach(() => {
        vi.clearAllMocks();
        document.body.style.overflow = '';
        document.body.style.paddingRight = '';
    });

    it('locks body scrolling while open and restores it on unmount', () => {
        fetchMyProfile.mockReturnValue(new Promise(() => {}));
        document.body.style.overflow = 'auto';

        const { unmount } = render(
            <ProfilePanel
                token="test-token"
                onClose={vi.fn()}
                onSessionExpired={vi.fn()}
                onLogout={vi.fn()}
            />
        );

        expect(document.body.style.overflow).toBe('hidden');

        unmount();

        expect(document.body.style.overflow).toBe('auto');
    });

    it('closes on backdrop click, but not when clicking inside the panel or on a scrollbar', () => {
        fetchMyProfile.mockReturnValue(new Promise(() => {}));
        const onClose = vi.fn();

        render(
            <ProfilePanel
                token="test-token"
                onClose={onClose}
                onSessionExpired={vi.fn()}
                onLogout={vi.fn()}
            />
        );

        const dialog = screen.getByRole('dialog');
        const overlay = dialog.parentElement;

        fireEvent.mouseDown(dialog);
        expect(onClose).not.toHaveBeenCalled();

        Object.defineProperty(overlay, 'offsetWidth', { configurable: true, value: 1000 });
        Object.defineProperty(overlay, 'clientWidth', { configurable: true, value: 984 });
        overlay.getBoundingClientRect = () => ({
            left: 0,
            top: 0,
            width: 1000,
            height: 800,
            right: 1000,
            bottom: 800
        });

        fireEvent.mouseDown(overlay, { clientX: 990, clientY: 200 });
        expect(onClose).not.toHaveBeenCalled();

        fireEvent.mouseDown(overlay, { clientX: 100, clientY: 200 });
        expect(onClose).toHaveBeenCalledTimes(1);
    });
});
