import { useState } from 'react';
import AuthPanel from '../AuthPanel';
import CreateLobbyModal from '../CreateLobbyModal';
import JoinLobbyModal from '../JoinLobbyModal';
import Recommendations from '../Recommendations';

// The start screen when the player is in no lobby: signing in, Create Lobby and Join Lobby,
// and recommendations for a signed-in player. Signed-in players create a lobby directly
// (through quickCreate, which waits for the connection); guests first enter a name.
function LobbyHome({
    auth,
    lobbyState,
    invite,
    quickCreate,
    isRaceConnected,
    connectionError,
    recommendations
}) {
    const { user, token, isSessionLoading, isAuthenticating } = auth;
    const { error, createLobby, clearError } = lobbyState;

    const [isCreateModalOpen, setIsCreateModalOpen] = useState(false);
    const [isJoinModalOpen, setIsJoinModalOpen] = useState(false);

    const isJoinLobbyModalOpen = isJoinModalOpen || invite.shouldPromptGuestInvite;

    function handleCreateClick() {
        invite.clearPendingInvite();
        clearError();

        if (user) {
            void quickCreate.run(user.userName);
            return;
        }

        setIsCreateModalOpen(true);
    }

    function handleJoinClick() {
        if (quickCreate.isInFlight) {
            return;
        }

        quickCreate.cancel();
        invite.clearPendingInvite();
        clearError();
        setIsJoinModalOpen(true);
    }

    function handleJoinModalClose() {
        const hadError = Boolean(error);
        clearError();
        setIsJoinModalOpen(false);

        if (invite.shouldPromptGuestInvite) {
            invite.dismissGuestInvitePrompt(hadError);
        }
    }

    const createLabel = quickCreate.isWaitingForConnection
        ? 'Connecting...'
        : quickCreate.isBusy
          ? 'Creating...'
          : 'Create Lobby';

    return (
        <div key="landing" className="screen-enter">
            <AuthPanel
                user={user}
                isLoading={isSessionLoading}
                onLogin={auth.onLogin}
                onRegister={auth.onRegister}
                onLogout={auth.onLogout}
            />

            {connectionError && (
                <p className="auth-error">Unable to connect to the race server. Retrying...</p>
            )}

            {error && !isCreateModalOpen && !isJoinLobbyModalOpen && (
                <p className="auth-error">{error}</p>
            )}

            <div className="button-container">
                <button
                    className="primary-btn"
                    disabled={isSessionLoading || isAuthenticating || quickCreate.isBusy}
                    onClick={handleCreateClick}
                >
                    {createLabel}
                </button>

                <button
                    className="primary-btn"
                    disabled={isSessionLoading || isAuthenticating || quickCreate.isInFlight}
                    onClick={handleJoinClick}
                >
                    Join Lobby
                </button>
            </div>

            <CreateLobbyModal
                isOpen={isCreateModalOpen}
                onClose={() => {
                    clearError();
                    setIsCreateModalOpen(false);
                }}
                onCreate={createLobby}
                serverError={error}
                isConnected={isRaceConnected}
            />

            {user && token && !isSessionLoading && (
                <Recommendations
                    key={recommendations.version}
                    token={token}
                    onStartChallenge={recommendations.onStartChallenge}
                    onSessionExpired={auth.onSessionExpired}
                />
            )}

            <JoinLobbyModal
                isOpen={isJoinLobbyModalOpen}
                onClose={handleJoinModalClose}
                onJoin={invite.joinWithInviteCleanup}
                userName={user?.userName}
                serverError={error}
                initialLobbyId={invite.shouldPromptGuestInvite ? invite.invitedLobbyId : ''}
                isInvite={invite.shouldPromptGuestInvite}
                isConnected={isRaceConnected}
            />
        </div>
    );
}

export default LobbyHome;
