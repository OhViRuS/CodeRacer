import LeaderboardFilters from './LeaderboardFilters';
import LeaderboardTable from './LeaderboardTable';
import useLeaderboard from '../hooks/useLeaderboard';
import '../styles/Leaderboard.css';

// The global leaderboard. Filters and loading live in useLeaderboard; this component only
// shows the header, the filters and the matching state (loading, error, empty or the table).
function LeaderboardPanel({ onSelectPlayer }) {
    const leaderboard = useLeaderboard();
    const { entries, loading, error } = leaderboard;

    return (
        <div className="leaderboard-panel">
            <div className="leaderboard-header">
                <h2>Global Leaderboard</h2>
                <button
                    type="button"
                    className="secondary-btn leaderboard-refresh-btn"
                    onClick={leaderboard.refresh}
                    disabled={loading}
                    aria-label="Refresh leaderboard"
                >
                    {loading ? 'Refreshing...' : 'Refresh'}
                </button>
            </div>
            <p className="leaderboard-note">New results can take up to 30 seconds to appear.</p>

            <LeaderboardFilters
                filters={leaderboard.filters}
                options={leaderboard.options}
                onSortBy={leaderboard.selectSortBy}
                onLanguage={leaderboard.selectLanguage}
                onDifficulty={leaderboard.selectDifficulty}
                onTopic={leaderboard.selectTopic}
            />

            {error && (
                <p className="auth-error" role="alert">
                    {error}
                </p>
            )}

            {loading && <p className="auth-status">Loading leaderboard...</p>}

            {!loading && !error && entries?.length === 0 && (
                <div className="leaderboard-empty">
                    <p>No ranked results for these filters yet.</p>
                </div>
            )}

            {!loading && !error && entries?.length > 0 && (
                <LeaderboardTable entries={entries} onSelectPlayer={onSelectPlayer} />
            )}
        </div>
    );
}

export default LeaderboardPanel;
