import PlayerLane from './PlayerLane';

// The list of player lanes shown during and after a multiplayer race.
// With showPositions, each lane is numbered (used for the final standings).
function MultiplayerStandings({ title, players, showPositions = false }) {
    return (
        <div className="multiplayer-progress">
            <h3>{title}</h3>

            {players.map((player, index) => (
                <PlayerLane
                    key={player.connectionId}
                    player={player}
                    position={showPositions ? index + 1 : null}
                />
            ))}
        </div>
    );
}

export default MultiplayerStandings;
