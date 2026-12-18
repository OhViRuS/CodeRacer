import { useState } from 'react';
import AuthPanel from '../AuthPanel';
import CreateLobbyModal from '../CreateLobbyModal';
import JoinLobbyModal from '../JoinLobbyModal';
import Recommendations from '../Recommendations';

// The start screen when the player is in no lobby: signing in, Create Lobby and Join Lobby,
// and recommendations for a signed-in player. Signed-in players create a lobby directly
// (through quickCreate, which waits for the connection); guests first enter a name.
// guestInvite: the invite link a guest opened, shown pre-filled in the Join Lobby dialog
//   ({ lobbyId, isPrompting, dismiss(hadError) }); onClearInvite forgets any pending invite.
function LobbyHome({
    auth,
    error,
    onCreateLobby,
    onJoinLobby,
    onClearError,
    guestInvite,
    onClearInvite,
    quickCreate,
    isRaceConnected,
    connectionError,
    onReconnectRaceHub,
    recommendations
}) {
    const { user, token, isSessionLoading, isAuthenticating } = auth;

    const [isCreateModalOpen, setIsCreateModalOpen] = useState(false);
    const [isJoinModalOpen, setIsJoinModalOpen] = useState(false);

    const isJoinLobbyModalOpen = isJoinModalOpen || guestInvite.isPrompting;

    function handleCreateClick() {
        onClearInvite();
        onClearError();
        if (!isRaceConnected) {
            onReconnectRaceHub?.();
        }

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
        onClearInvite();
        onClearError();
        if (!isRaceConnected) {
            onReconnectRaceHub?.();
        }
        setIsJoinModalOpen(true);
    }

    function handleJoinModalClose() {
        const hadError = Boolean(error);
        onClearError();
        setIsJoinModalOpen(false);

        if (guestInvite.isPrompting) {
            guestInvite.dismiss(hadError);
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
                    onClearError();
                    setIsCreateModalOpen(false);
                }}
                onCreate={onCreateLobby}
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
                onJoin={onJoinLobby}
                userName={user?.userName}
                serverError={error}
                initialLobbyId={guestInvite.isPrompting ? guestInvite.lobbyId : ''}
                isInvite={guestInvite.isPrompting}
                isConnected={isRaceConnected}
            />
        </div>
    );
}

export default LobbyHome;
