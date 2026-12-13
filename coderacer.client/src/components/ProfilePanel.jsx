import { useEffect, useRef, useState } from 'react';
import { fetchMyProfile } from '../api/profileApi';
import { formatDateTime, formatDuration, parseTimeSpan } from '../utils/timeFormat';
import '../styles/Profile.css';

function TrendChart({ points }) {
    if (points.length < 2) {
        return (
            <p className="profile-muted">Complete at least two races to see your progress chart.</p>
        );
    }

    const width = 520;
    const height = 170;
    const speeds = points.map(point => point.typingSpeed);
    const maximumSpeed = Math.max(...speeds, 1);
    const getCoordinates = (getValue, maximum) =>
        points
            .map((point, index) => {
                const x = (index / (points.length - 1)) * width;
                const y = height - (getValue(point) / maximum) * (height - 20);
                return `${x},${y}`;
            })
            .join(' ');
    const speedCoordinates = getCoordinates(point => point.typingSpeed, maximumSpeed);
    const accuracyCoordinates = getCoordinates(point => point.accuracy, 100);

    return (
        <div>
            <svg
                className="profile-chart"
                viewBox={`0 0 ${width} ${height}`}
                role="img"
                aria-label="Typing speed and accuracy trend"
            >
                <polyline
                    points={speedCoordinates}
                    fill="none"
                    stroke="#f59e0b"
                    strokeWidth="4"
                    strokeLinecap="round"
                    strokeLinejoin="round"
                />
                <polyline
                    points={accuracyCoordinates}
                    fill="none"
                    stroke="#60a5fa"
                    strokeWidth="4"
                    strokeLinecap="round"
                    strokeLinejoin="round"
                />
                {points.map((point, index) => {
                    const [speedX, speedY] = speedCoordinates.split(' ')[index].split(',');
                    const [accuracyX, accuracyY] = accuracyCoordinates.split(' ')[index].split(',');
                    return (
                        <g key={`${point.date}-${index}`}>
                            <circle cx={speedX} cy={speedY} r="5" fill="#fed7aa" />
                            <circle cx={accuracyX} cy={accuracyY} r="5" fill="#bfdbfe" />
                        </g>
                    );
                })}
            </svg>
            <div className="profile-chart-legend">
                <span>
                    <i className="chart-key chart-key-speed" />
                    Typing speed (WPM)
                </span>
                <span>
                    <i className="chart-key chart-key-accuracy" />
                    Accuracy (%)
                </span>
            </div>
            <div className="profile-chart-labels">
                <span>Earliest result shown</span>
                <span>Most recent result</span>
            </div>
        </div>
    );
}

function ProfilePanel({ token, onClose, onSessionExpired, onLogout }) {
    const [profile, setProfile] = useState(null);
    const [error, setError] = useState(null);

    const onSessionExpiredRef = useRef(onSessionExpired);
    const onCloseRef = useRef(onClose);

    useEffect(() => {
        onSessionExpiredRef.current = onSessionExpired;
    }, [onSessionExpired]);

    useEffect(() => {
        onCloseRef.current = onClose;
    }, [onClose]);

    useEffect(() => {
        if (!token) {
            onCloseRef.current?.();
            return;
        }

        let cancelled = false;

        fetchMyProfile(token)
            .then(data => {
                if (!cancelled) {
                    setProfile(data);
                }
            })
            .catch(fetchError => {
                if (cancelled) {
                    return;
                }
                if (fetchError.status === 401) {
                    onSessionExpiredRef.current?.();
                    onCloseRef.current?.();
                    return;
                }
                setError(fetchError.message);
            });

        return () => {
            cancelled = true;
        };
    }, [token]);

    useEffect(() => {
        if (!token) {
            return undefined;
        }

        const previousOverflow = document.body.style.overflow;
        const previousPaddingRight = document.body.style.paddingRight;
        const scrollbarWidth = window.innerWidth - document.documentElement.clientWidth;

        document.body.style.overflow = 'hidden';
        if (scrollbarWidth > 0) {
            document.body.style.paddingRight = `${scrollbarWidth}px`;
        }

        return () => {
            document.body.style.overflow = previousOverflow;
            document.body.style.paddingRight = previousPaddingRight;
        };
    }, [token]);

    if (!token) {
        return null;
    }

    function handleOverlayMouseDown(event) {
        if (event.target !== event.currentTarget) {
            return;
        }

        const rect = event.currentTarget.getBoundingClientRect();
        const isOnVerticalScrollbar =
            event.currentTarget.offsetWidth > event.currentTarget.clientWidth &&
            event.clientX >= rect.left + event.currentTarget.clientWidth;
        const isOnHorizontalScrollbar =
            event.currentTarget.offsetHeight > event.currentTarget.clientHeight &&
            event.clientY >= rect.top + event.currentTarget.clientHeight;

        if (isOnVerticalScrollbar || isOnHorizontalScrollbar) {
            return;
        }

        onClose();
    }

    return (
        <div className="profile-overlay" role="presentation" onMouseDown={handleOverlayMouseDown}>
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
                        <div className="profile-summary-grid">
                            <div>
                                <strong>{profile.skillLevel}</strong>
                                <span>Skill level</span>
                            </div>
                            <div>
                                <strong>{profile.statistics.totalRaces}</strong>
                                <span>Completed races</span>
                            </div>
                            <div>
                                <strong>{profile.statistics.averageTypingSpeed.toFixed(1)}</strong>
                                <span>Average typing speed (WPM)</span>
                            </div>
                            <div>
                                <strong>{profile.statistics.averageAccuracy.toFixed(1)}%</strong>
                                <span>Average accuracy</span>
                            </div>
                            <div>
                                <strong>{profile.statistics.totalMistakes}</strong>
                                <span>Total mistakes</span>
                            </div>
                        </div>

                        <section className="profile-section">
                            <h3>Performance trend</h3>
                            <p className="profile-section-note">
                                Last 15 completed results. Each point shows the typing speed and
                                accuracy from one race.
                            </p>
                            <TrendChart points={profile.trend} />
                        </section>

                        <section className="profile-section">
                            <h3>Best leaderboard placement</h3>
                            <div className="profile-rank-card">
                                <div>
                                    <strong>
                                        {profile.leaderboardRank.rank
                                            ? `#${profile.leaderboardRank.rank}`
                                            : 'Not ranked yet'}
                                    </strong>
                                </div>
                                <p>
                                    {profile.leaderboardRank.rank
                                        ? `${profile.leaderboardRank.sortBy} · ${profile.leaderboardRank.language} · ${profile.leaderboardRank.difficulty} · ${profile.leaderboardRank.topic ?? 'All topics'}`
                                        : 'Complete a race to appear on the leaderboard.'}
                                </p>
                            </div>
                        </section>

                        <section className="profile-section">
                            <h3>Language performance</h3>
                            {profile.languageStats.length === 0 ? (
                                <p className="profile-muted">
                                    Your language breakdown will appear after your first race.
                                </p>
                            ) : (
                                <div className="profile-language-list">
                                    {profile.languageStats.map(stat => (
                                        <div key={stat.language} className="profile-language-row">
                                            <div>
                                                <div className="profile-language-header">
                                                    <strong>{stat.language}</strong>
                                                    <span className="profile-skill-badge">
                                                        {stat.skillLevel}
                                                    </span>
                                                </div>
                                                <span>
                                                    {stat.races} race{stat.races !== 1 ? 's' : ''}
                                                </span>
                                            </div>
                                            <div>
                                                <strong>
                                                    {stat.averageTypingSpeed.toFixed(1)} WPM
                                                </strong>
                                                <span>
                                                    {stat.averageAccuracy.toFixed(1)}% accuracy
                                                </span>
                                            </div>
                                        </div>
                                    ))}
                                </div>
                            )}
                        </section>

                        <section className="profile-section">
                            <h3>Personal bests</h3>
                            <div className="profile-records">
                                <span>
                                    Best typing speed{' '}
                                    <strong>
                                        {profile.statistics.bestTypingSpeed.toFixed(1)} WPM
                                    </strong>
                                </span>
                                <span>
                                    Best accuracy{' '}
                                    <strong>{profile.statistics.bestAccuracy.toFixed(1)}%</strong>
                                </span>
                                <span>
                                    Fastest completion time{' '}
                                    <strong>
                                        {formatDuration(
                                            parseTimeSpan(profile.statistics.bestCompletionTime)
                                        )}
                                    </strong>
                                </span>
                                <span>
                                    Latest completed race{' '}
                                    <strong>
                                        {profile.recentResults[0]
                                            ? formatDateTime(profile.recentResults[0].createdAt)
                                            : '—'}
                                    </strong>
                                </span>
                            </div>
                        </section>

                        <section className="profile-section">
                            <h3>Recent races</h3>
                            {profile.recentResults.length === 0 ? (
                                <p className="profile-muted">
                                    Your completed races will appear here.
                                </p>
                            ) : (
                                <div className="profile-races">
                                    {profile.recentResults.slice(0, 5).map(result => (
                                        <div className="profile-race-row" key={result.id}>
                                            <span>{formatDateTime(result.createdAt)}</span>
                                            <strong>{result.typingSpeed.toFixed(1)} WPM</strong>
                                            <span>{result.accuracy.toFixed(1)}% accuracy</span>
                                        </div>
                                    ))}
                                </div>
                            )}
                        </section>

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
