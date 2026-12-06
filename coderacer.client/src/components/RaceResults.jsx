import StatCard from './StatCard';

function RaceResults({ time, wpm, accuracy, mistakes }) {
    return (
        <div className="race-results">
            <h2>Race Results</h2>

            <div className="race-stats">
                <StatCard label="WPM" value={wpm} />
                <StatCard label="Accuracy" value={`${accuracy}%`} />
                <StatCard label="Mistakes" value={mistakes} />
                <StatCard label="Time" value={`${time.toFixed(1)}s`} />
            </div>
        </div>
    );
}

export default RaceResults;
