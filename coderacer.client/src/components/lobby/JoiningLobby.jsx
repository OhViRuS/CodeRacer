// Shown while an invite link is being used to join a lobby: connecting, joining, or the
// failure with Retry. Cancel is blocked only while the join request itself is running.
function JoiningLobby({ invite, error, connectionError }) {
    const status = invite.isInviteJoinFailed
        ? 'Could not join lobby '
        : invite.isInviteJoinInFlight
          ? 'Joining lobby '
          : 'Connecting to lobby ';

    return (
        <div key="joining-lobby" className="lobby-card">
            <h2>Joining Lobby</h2>

            <p>
                {status}
                <code>{invite.invitedLobbyId}</code>
                {invite.isInviteJoinFailed ? '.' : '...'}
            </p>

            {error && <p className="auth-error">{error}</p>}

            {connectionError && (
                <p className="auth-error">Unable to connect to the race server. Retrying...</p>
            )}

            <div className="lobby-actions">
                <button
                    type="button"
                    className="secondary-btn"
                    disabled={invite.isInviteJoinInFlight}
                    onClick={invite.cancelInviteJoin}
                >
                    Cancel
                </button>

                {invite.isInviteJoinFailed && (
                    <button type="button" className="primary-btn" onClick={invite.retryInviteJoin}>
                        Retry
                    </button>
                )}
            </div>
        </div>
    );
}

export default JoiningLobby;
