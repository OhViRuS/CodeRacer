// One player's row in a multiplayer race: name, progress, speed and a progress bar.
function PlayerLane({ player, position = null }) {
    const percent = Math.min(100, Math.max(0, Math.round(player.progressPercentage)));

    return (
        <div className="multiplayer-player">
            <div className="lane-head">
                <span className="lane-name">
                    {position ? `${position}. ` : ''}
                    {player.userName}
                </span>

                <span className="lane-stats">
                    {percent}% · {Math.round(player.wpm)} WPM
                    {player.isFinished && <span className="lane-finished"> · Finished</span>}
                </span>
            </div>

            <div className="lane-track">
                <div
                    className={player.isFinished ? 'lane-fill is-finished' : 'lane-fill'}
                    style={{ width: `${percent}%` }}
                />
            </div>
        </div>
    );
}

export default PlayerLane;
