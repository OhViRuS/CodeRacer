import { formatDateTime, formatDuration, parseTimeSpan } from '../../utils/timeFormat';
import TrendChart from './TrendChart';

// The profile's sections. Each one only shows the part of the profile it is given.

function ProfileSection({ title, note, children }) {
    return (
        <section className="profile-section">
            <h3>{title}</h3>
            {note && <p className="profile-section-note">{note}</p>}
            {children}
        </section>
    );
}

export function ProfileSummary({ skillLevel, statistics }) {
    const figures = [
        [skillLevel, 'Skill level'],
        [statistics.totalRaces, 'Completed races'],
        [statistics.averageTypingSpeed.toFixed(1), 'Average typing speed (WPM)'],
        [`${statistics.averageAccuracy.toFixed(1)}%`, 'Average accuracy'],
        [statistics.totalMistakes, 'Total mistakes']
    ];

    return (
        <div className="profile-summary-grid">
            {figures.map(([value, label]) => (
                <div key={label}>
                    <strong>{value}</strong>
                    <span>{label}</span>
                </div>
            ))}
        </div>
    );
}

export function PerformanceTrend({ trend }) {
    return (
        <ProfileSection
            title="Performance trend"
            note="Last 15 completed results. Each point shows the typing speed and accuracy from one race."
        >
            <TrendChart points={trend} />
        </ProfileSection>
    );
}

export function LeaderboardPlacement({ placement, isOwnProfile = true }) {
    return (
        <ProfileSection title="Best leaderboard placement">
            <div className="profile-rank-card">
                <div>
                    <strong>{placement.rank ? `#${placement.rank}` : 'Not ranked yet'}</strong>
                </div>
                <p>
                    {placement.rank
                        ? `${placement.sortBy} · ${placement.language} · ${placement.difficulty} · ${placement.topic ?? 'All topics'}`
                        : isOwnProfile
                          ? 'Complete a race to appear on the leaderboard.'
                          : 'No leaderboard placement yet.'}
                </p>
            </div>
        </ProfileSection>
    );
}

export function LanguagePerformance({ languageStats, isOwnProfile = true }) {
    return (
        <ProfileSection title="Language performance">
            {languageStats.length === 0 ? (
                <p className="profile-muted">
                    {isOwnProfile
                        ? 'Your language breakdown will appear after your first race.'
                        : 'No language stats recorded yet.'}
                </p>
            ) : (
                <div className="profile-language-list">
                    {languageStats.map(stat => (
                        <div key={stat.language} className="profile-language-row">
                            <div>
                                <div className="profile-language-header">
                                    <strong>{stat.language}</strong>
                                    <span className="profile-skill-badge">{stat.skillLevel}</span>
                                </div>
                                <span>
                                    {stat.races} race{stat.races !== 1 ? 's' : ''}
                                </span>
                            </div>
                            <div>
                                <strong>{stat.averageTypingSpeed.toFixed(1)} WPM</strong>
                                <span>{stat.averageAccuracy.toFixed(1)}% accuracy</span>
                            </div>
                        </div>
                    ))}
                </div>
            )}
        </ProfileSection>
    );
}

export function PersonalBests({ statistics, latestRace }) {
    return (
        <ProfileSection title="Personal bests">
            <div className="profile-records">
                <span>
                    Best typing speed <strong>{statistics.bestTypingSpeed.toFixed(1)} WPM</strong>
                </span>
                <span>
                    Best accuracy <strong>{statistics.bestAccuracy.toFixed(1)}%</strong>
                </span>
                <span>
                    Fastest completion time{' '}
                    <strong>{formatDuration(parseTimeSpan(statistics.bestCompletionTime))}</strong>
                </span>
                <span>
                    Latest completed race{' '}
                    <strong>{latestRace ? formatDateTime(latestRace.createdAt) : '—'}</strong>
                </span>
            </div>
        </ProfileSection>
    );
}

export const RECENT_RACES_SHOWN = 5;

export function RecentRaces({ results, isOwnProfile = true }) {
    return (
        <ProfileSection title="Recent races">
            {results.length === 0 ? (
                <p className="profile-muted">
                    {isOwnProfile
                        ? 'Your completed races will appear here.'
                        : 'No completed races yet.'}
                </p>
            ) : (
                <div className="profile-races">
                    {results.slice(0, RECENT_RACES_SHOWN).map(result => (
                        <div className="profile-race-row" key={result.id}>
                            <span>{formatDateTime(result.createdAt)}</span>
                            <strong>{result.typingSpeed.toFixed(1)} WPM</strong>
                            <span>{result.accuracy.toFixed(1)}% accuracy</span>
                        </div>
                    ))}
                </div>
            )}
        </ProfileSection>
    );
}
