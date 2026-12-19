import { afterEach, describe, expect, it } from 'vitest';
import { clearPasswordResetTokenFromUrl, getPasswordResetToken } from './passwordResetLink';

describe('passwordResetLink', () => {
    afterEach(() => {
        window.history.replaceState(null, '', '/');
    });

    it('reads and trims the reset token', () => {
        expect(getPasswordResetToken('?reset=abc_DEF-123')).toBe('abc_DEF-123');
        expect(getPasswordResetToken('?lobby=ROOM1&reset=%20tok%20')).toBe('tok');
    });

    it('returns null when there is no token', () => {
        expect(getPasswordResetToken('')).toBeNull();
        expect(getPasswordResetToken('?lobby=ROOM1')).toBeNull();
        expect(getPasswordResetToken('?reset=')).toBeNull();
        expect(getPasswordResetToken('?reset=%20%20')).toBeNull();
    });

    it('removes only the reset token from the current URL', () => {
        window.history.replaceState(null, '', '/?lang=cs&reset=secret#top');

        clearPasswordResetTokenFromUrl();

        expect(window.location.search).toBe('?lang=cs');
        expect(window.location.hash).toBe('#top');
        expect(window.location.href).not.toContain('secret');
    });

    it('leaves the URL alone when there is no token', () => {
        window.history.replaceState(null, '', '/?lang=cs');

        clearPasswordResetTokenFromUrl();

        expect(window.location.search).toBe('?lang=cs');
    });
});
