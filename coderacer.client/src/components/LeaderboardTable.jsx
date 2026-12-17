import { formatDateTime, formatDuration, parseTimeSpan } from '../utils/timeFormat';

// Places 1-3 get a medal badge; everyone else a plain number.
function RankBadge({ rank }) {
    if (rank >= 1 && rank <= 3) {
        return <span className={`rank-badge rank-${rank}`}>{rank}</span>;
    }

    return <span className="rank-other">{rank}</span>;
}

// The ranked results. Only formats what it is given; loading is done by useLeaderboard.
function LeaderboardTable({ entries }) {
    return (
        <div className="leaderboard-table-wrapper">
            <table className="leaderboard-table">
                <thead>
                    <tr>
                        <th className="leaderboard-rank">#</th>
                        <th>Player</th>
                        <th>WPM</th>
                        <th>Accuracy</th>
                        <th>Time</th>
                        <th>Mistakes</th>
                        <th>Date</th>
                    </tr>
                </thead>
                <tbody>
                    {entries.map(entry => (
                        <tr key={entry.raceResultId}>
                            <td className="leaderboard-rank">
                                <RankBadge rank={entry.rank} />
                            </td>
                            <td className="leaderboard-user">{entry.userName}</td>
                            <td className="leaderboard-speed">{entry.typingSpeed.toFixed(1)}</td>
                            <td>{entry.accuracy.toFixed(1)}%</td>
                            <td>{formatDuration(parseTimeSpan(entry.completionTime))}</td>
                            <td>{entry.mistakes}</td>
                            <td>{formatDateTime(entry.createdAt)}</td>
                        </tr>
                    ))}
                </tbody>
            </table>
        </div>
    );
}

export default LeaderboardTable;
