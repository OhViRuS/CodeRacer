import { afterEach, describe, expect, it, vi } from 'vitest';
import {
    buildLobbyInviteUrl,
    clearInvitedLobbyIdFromUrl,
    copyTextToClipboard,
    extractLobbyIdFromInput,
    getInvitedLobbyId
} from './lobbyInvite';

describe('lobbyInvite', () => {
    afterEach(() => {
        window.history.replaceState(null, '', '/');
        vi.restoreAllMocks();
    });

    it('reads and trims the lobby query parameter', () => {
        expect(getInvitedLobbyId('?lobby=ABC123')).toBe('ABC123');
        expect(getInvitedLobbyId('?foo=1&lobby=%20ROOM-9%20')).toBe('ROOM-9');
        expect(getInvitedLobbyId('?lobby=   ')).toBeNull();
        expect(getInvitedLobbyId('')).toBeNull();
    });

    it('builds a clean invite URL for a lobby ID', () => {
        expect(buildLobbyInviteUrl('ABC123', 'https://coderacer.test/play#section')).toBe(
            'https://coderacer.test/play?lobby=ABC123'
        );
    });

    it('removes only the lobby parameter from the current URL', () => {
        window.history.replaceState(null, '', '/?lang=cs&lobby=ABC123#top');

        clearInvitedLobbyIdFromUrl();

        expect(window.location.search).toBe('?lang=cs');
        expect(window.location.hash).toBe('#top');
    });

    it('extracts a lobby ID from either a plain code or a pasted invite URL', () => {
        expect(extractLobbyIdFromInput('  ABC123  ')).toBe('ABC123');
        expect(extractLobbyIdFromInput('https://coderacer.test/?lobby=XYZ789')).toBe('XYZ789');
        expect(extractLobbyIdFromInput('   ')).toBe('');
    });

    it('copies text using the Clipboard API when available', async () => {
        const writeText = vi.fn().mockResolvedValue(undefined);
        Object.defineProperty(navigator, 'clipboard', {
            configurable: true,
            value: { writeText }
        });

        const copied = await copyTextToClipboard('https://coderacer.test/?lobby=ABC123');

        expect(copied).toBe(true);
        expect(writeText).toHaveBeenCalledWith('https://coderacer.test/?lobby=ABC123');
    });
});
