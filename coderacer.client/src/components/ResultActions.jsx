// What the player can do after finishing: type the next imported snippet, wait for the other
// racers, or go back to the lobby.
function ResultActions({
    canGoToNextSnippet,
    isWaitingForPlayers,
    error = null,
    onNextSnippet,
    onExit,
    onLeaveMultiplayer
}) {
    if (canGoToNextSnippet) {
        return (
            <>
                <button type="button" className="primary-btn" onClick={onNextSnippet}>
                    Next Snippet
                </button>

                <button type="button" className="secondary-btn" onClick={onExit}>
                    Back to Lobby
                </button>
            </>
        );
    }

    if (isWaitingForPlayers) {
        return (
            <>
                <p className="waiting-for-players">Waiting for other players to finish...</p>

                {error && <p className="auth-error">{error}</p>}

                <button type="button" className="secondary-btn" onClick={onLeaveMultiplayer}>
                    Leave Lobby
                </button>
            </>
        );
    }

    return (
        <button type="button" className="primary-btn" onClick={onExit}>
            Back to Lobby
        </button>
    );
}

export default ResultActions;
