import { useEffect } from 'react';
import useBodyScrollLock from '../hooks/useBodyScrollLock';
import useProfile from '../hooks/useProfile';
import {
    LanguagePerformance,
    LeaderboardPlacement,
    PerformanceTrend,
    PersonalBests,
    ProfileSummary,
    RecentRaces
} from './profile/ProfileSections';
import '../styles/Profile.css';

const EMPTY_MESSAGES = {
    own: {
        placement: 'Complete a race to appear on the leaderboard.',
        languages: 'Your language breakdown will appear after your first race.',
        recentRaces: 'Your completed races will appear here.'
    },
    player: {
        placement: 'No leaderboard placement yet.',
        languages: 'No language stats recorded yet.',
        recentRaces: 'No completed races yet.'
    }
};

// The profile overlay. Supports either the signed-in player's own profile (token, no userId)
// or another player's public profile (userId). Loading is done by useProfile, the scroll lock
// by useBodyScrollLock, and each section is its own component.
function ProfilePanel({
    token = null,
    userId = null,
    initialUserName = null,
    onClose,
    onSessionExpired,
    onLogout
}) {
    const isOwnProfile = !userId;
    const emptyMessages = isOwnProfile ? EMPTY_MESSAGES.own : EMPTY_MESSAGES.player;
    const isVisible = isOwnProfile ? Boolean(token) : true;
    const { profile, error } = useProfile(token, { userId, onSessionExpired, onClose });
    useBodyScrollLock(isVisible);

    useEffect(() => {
        if (!isVisible) {
            return undefined;
        }

        function handleKeyDown(event) {
            if (event.key === 'Escape') {
                onClose?.();
            }
        }

        window.addEventListener('keydown', handleKeyDown);
        return () => window.removeEventListener('keydown', handleKeyDown);
    }, [isVisible, onClose]);

    if (!isVisible) {
        return null;
    }

    return (
        <div
            className="profile-overlay"
            role="presentation"
            onMouseDown={event => {
                if (event.target === event.currentTarget) {
                    onClose();
                }
            }}
        >
            <section
                className="profile-panel"
                role="dialog"
                aria-modal="true"
                aria-labelledby="profile-title"
            >
                <div className="profile-header">
                    <div>
                        <p className="profile-kicker">
                            {isOwnProfile ? 'Your profile' : 'Player profile'}
                        </p>
                        <h2 id="profile-title">
                            {profile?.user.userName ?? initialUserName ?? 'Profile'}
                        </h2>
                    </div>
                    <button
                        className="profile-close"
                        type="button"
                        onClick={onClose}
                        aria-label="Close profile"
                    >
                        ×
                    </button>
                </div>

                {error && (
                    <p className="auth-error" role="alert">
                        {error}
                    </p>
                )}
                {!profile && !error && <p className="auth-status">Loading profile...</p>}

                {profile && (
                    <>
                        <ProfileSummary
                            skillLevel={profile.skillLevel}
                            statistics={profile.statistics}
                        />
                        <PerformanceTrend trend={profile.trend} />
                        <LeaderboardPlacement
                            placement={profile.leaderboardRank}
                            emptyMessage={emptyMessages.placement}
                        />
                        <LanguagePerformance
                            languageStats={profile.languageStats}
                            emptyMessage={emptyMessages.languages}
                        />
                        <PersonalBests
                            statistics={profile.statistics}
                            latestRace={profile.recentResults[0] ?? null}
                        />
                        <RecentRaces
                            results={profile.recentResults}
                            emptyMessage={emptyMessages.recentRaces}
                        />

                        <div className="profile-actions">
                            {isOwnProfile && onLogout && (
                                <button className="secondary-btn" type="button" onClick={onLogout}>
                                    Logout
                                </button>
                            )}
                            <button className="primary-btn" type="button" onClick={onClose}>
                                {isOwnProfile ? 'Back to racing' : 'Close'}
                            </button>
                        </div>
                    </>
                )}
            </section>
        </div>
    );
}

export default ProfilePanel;
