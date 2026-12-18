// How much of the snippet has been typed correctly, as a bar from START to FINISH.
function TypingProgressBar({ correctCharacters, totalCharacters }) {
    const percent = (correctCharacters / totalCharacters) * 100;

    return (
        <div className="progress-section">
            <div className="progress-labels">
                <span>START</span>
                <span>FINISH</span>
            </div>

            <div className="progress-track">
                <div className="progress-fill" style={{ width: `${percent}%` }} />

                <span className="progress-marker" style={{ left: `${percent}%` }}>
                    &lt;/&gt;
                </span>
            </div>

            <div className="progress-percentage">{Math.round(percent)}%</div>
        </div>
    );
}

export default TypingProgressBar;
