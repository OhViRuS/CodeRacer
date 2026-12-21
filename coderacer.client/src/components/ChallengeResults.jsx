import RaceResults from './RaceResults';
import SaveStatus from './SaveStatus';
import MultiplayerStandings from './MultiplayerStandings';

// The screen after a challenge: the player's numbers, the standings in a multiplayer race and
// whether the result was saved. What the player can do next is passed in as children.
function ChallengeResults({
    stats,
    standings = null,
    isFinalStandings = false,
    saveResult,
    children
}) {
    return (
        <div className="typing-challenge results-screen">
            <h2 className="challenge-title">Race Complete</h2>

            <RaceResults
                time={stats.time}
                wpm={stats.wpm}
                accuracy={stats.accuracy}
                mistakes={stats.mistakes}
            />

            {standings && (
                <MultiplayerStandings
                    title={isFinalStandings ? 'Final Standings' : 'Players'}
                    players={standings}
                    showPositions={isFinalStandings}
                />
            )}

            <SaveStatus
                status={saveResult.status}
                sessionExpired={saveResult.sessionExpired}
                message={saveResult.message}
                canRetry={saveResult.canRetry}
                onRetry={saveResult.retry}
            />

            {children}
        </div>
    );
}

export default ChallengeResults;
