import { fireEvent, render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { fetchMyProfile, fetchPublicProfile } from '../api/profileApi';
import ProfilePanel from './ProfilePanel';

vi.mock('../api/profileApi', () => ({
    fetchMyProfile: vi.fn(),
    fetchPublicProfile: vi.fn()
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

    it('closes on backdrop click, but not when clicking inside the scrollable panel', () => {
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

        fireEvent.mouseDown(overlay);
        expect(onClose).toHaveBeenCalledTimes(1);
    });

    it('renders another player public profile without a logout button', async () => {
        fetchPublicProfile.mockResolvedValue({
            user: { id: 'u2', userName: 'ben' },
            skillLevel: 'Unrated',
            statistics: {
                totalRaces: 0,
                averageTypingSpeed: 0,
                averageAccuracy: 0,
                bestTypingSpeed: 0,
                bestAccuracy: 0,
                bestCompletionTime: null,
                totalMistakes: 0
            },
            trend: [],
            languageStats: [],
            recentResults: [],
            leaderboardRank: {
                rank: null,
                sortBy: 'TypingSpeed',
                language: 'Python',
                difficulty: 'Easy',
                topic: null
            }
        });

        render(<ProfilePanel userId="u2" initialUserName="ben" onClose={vi.fn()} />);

        expect(screen.getByText('Player profile')).toBeInTheDocument();
        expect(await screen.findByText('No completed races yet.')).toBeInTheDocument();
        expect(screen.queryByRole('button', { name: 'Logout' })).not.toBeInTheDocument();
        expect(screen.getByRole('button', { name: 'Close' })).toBeInTheDocument();
    });
});
