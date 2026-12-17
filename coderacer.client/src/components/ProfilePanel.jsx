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

// The profile overlay. Loading is done by useProfile, the scroll lock by useBodyScrollLock,
// and each section is its own component; this one only arranges them in a dialog.
function ProfilePanel({ token, onClose, onSessionExpired, onLogout }) {
    const { profile, error } = useProfile(token, { onSessionExpired, onClose });
    useBodyScrollLock(Boolean(token));

    if (!token) {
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
                        <p className="profile-kicker">Your profile</p>
                        <h2 id="profile-title">{profile?.user.userName ?? 'Profile'}</h2>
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
                        <LeaderboardPlacement placement={profile.leaderboardRank} />
                        <LanguagePerformance languageStats={profile.languageStats} />
                        <PersonalBests
                            statistics={profile.statistics}
                            latestRace={profile.recentResults[0] ?? null}
                        />
                        <RecentRaces results={profile.recentResults} />

                        <div className="profile-actions">
                            <button className="secondary-btn" type="button" onClick={onLogout}>
                                Logout
                            </button>
                            <button className="primary-btn" type="button" onClick={onClose}>
                                Back to racing
                            </button>
                        </div>
                    </>
                )}
            </section>
        </div>
    );
}

export default ProfilePanel;
