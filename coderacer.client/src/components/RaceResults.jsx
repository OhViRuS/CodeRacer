function RaceResults({ time, wpm, accuracy, mistakes }) {
    return (
        <div className="race-results">
            <h2>Race Results</h2>

            <div className="race-stats">
                <div className="stat-card">
                    <span className="stat-value">{wpm}</span>
                    <span className="stat-label">WPM</span>
                </div>

                <div className="stat-card">
                    <span className="stat-value">{accuracy}%</span>
                    <span className="stat-label">Accuracy</span>
                </div>

                <div className="stat-card">
                    <span className="stat-value">{mistakes}</span>
                    <span className="stat-label">Mistakes</span>
                </div>

                <div className="stat-card">
                    <span className="stat-value">{time.toFixed(1)}s</span>
                    <span className="stat-label">Time</span>
                </div>
            </div>
        </div>
    );
}

export default RaceResults;
