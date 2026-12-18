const STATUS_TEXT = {
    connecting: 'Connecting to lobby ',
    joining: 'Joining lobby ',
    failed: 'Could not join lobby '
};

// Shown while an invite link is being used to join a lobby: connecting, joining, or the
// failure with Retry. Cancel is blocked only while the join request itself is running.
//   status: 'connecting' | 'joining' | 'failed'
function JoiningLobby({ lobbyId, status, error, connectionError, onCancel, onRetry }) {
    return (
        <div key="joining-lobby" className="lobby-card">
            <h2>Joining Lobby</h2>

            <p>
                {STATUS_TEXT[status]}
                <code>{lobbyId}</code>
                {status === 'failed' ? '.' : '...'}
            </p>

            {error && <p className="auth-error">{error}</p>}

            {connectionError && (
                <p className="auth-error">Unable to connect to the race server. Retrying...</p>
            )}

            <div className="lobby-actions">
                <button
                    type="button"
                    className="secondary-btn"
                    disabled={status === 'joining'}
                    onClick={onCancel}
                >
                    Cancel
                </button>

                {status === 'failed' && (
                    <button type="button" className="primary-btn" onClick={onRetry}>
                        Retry
                    </button>
                )}
            </div>
        </div>
    );
}

export default JoiningLobby;
