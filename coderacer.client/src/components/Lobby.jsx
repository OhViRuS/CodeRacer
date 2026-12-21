import SourceFileImport from './SourceFileImport';
import JoiningLobby from './lobby/JoiningLobby';
import LobbyHome from './lobby/LobbyHome';
import LobbyRoom from './lobby/LobbyRoom';
import useLobbyInvite from '../hooks/useLobbyInvite';
import useQueuedAction from '../hooks/useQueuedAction';
import LobbyChat from './LobbyChat';

// Picks the lobby screen: inside a lobby, joining one through an invite link, or the start
// screen. The invite flow and the quick create are kept here, above the screens, because they
// carry on while the screen changes (an invite join or a create ends inside a lobby).
function Lobby({
    onStartImportedChallenge,
    onStartRecommendedChallenge,
    recommendationsVersion,
    token,
    onSessionExpired,
    user,
    isSessionLoading,
    isAuthenticating,
    onLogin,
    onRegister,
    onLogout,
    raceConnection,
    isRaceConnected,
    connectionError,
    onReconnectRaceHub,
    lobbyState,
    onSelectPlayer
}) {
    const { lobby, error, createLobby, joinLobby, closeLobby, leaveLobby, startGame, clearError } =
        lobbyState;

    const invite = useLobbyInvite({
        lobby,
        user,
        isSessionLoading,
        isAuthenticating,
        isRaceConnected,
        joinLobby,
        clearError
    });

    const quickCreate = useQueuedAction({
        isActive: Boolean(user && !lobby),
        isConnected: isRaceConnected,
        action: userName => createLobby(userName)
    });

    if (lobby) {
        const isHost = lobby.hostConnectionId === raceConnection?.connectionId;
        const currentPlayer = lobby.players.find(
            player => player.connectionId === raceConnection?.connectionId
        );
        const currentUserName = user?.userName ?? currentPlayer?.userName ?? null;

        return (
            <>
                <div className="lobby-room-with-chat">
                    <LobbyRoom
                        lobby={lobby}
                        isHost={isHost}
                        error={error}
                        isLinkCopied={invite.isLinkCopied}
                        onCopyInviteLink={invite.copyInviteLink}
                        onStartGame={startGame}
                        onCloseLobby={closeLobby}
                        onLeaveLobby={leaveLobby}
                        onSelectPlayer={onSelectPlayer}
                    />

                    <LobbyChat
                        key={lobby.id}
                        connection={raceConnection}
                        lobbyId={lobby.id}
                        isConnected={isRaceConnected}
                        currentUserName={currentUserName}
                    />
                </div>

                {isHost && <SourceFileImport onStartChallenge={onStartImportedChallenge} />}
            </>
        );
    }

    if (invite.isPreparingInviteJoin) {
        return (
            <JoiningLobby
                lobbyId={invite.invitedLobbyId}
                status={
                    invite.isInviteJoinFailed
                        ? 'failed'
                        : invite.isInviteJoinInFlight
                          ? 'joining'
                          : 'connecting'
                }
                error={error}
                connectionError={connectionError}
                onCancel={invite.cancelInviteJoin}
                onRetry={() => {
                    onReconnectRaceHub?.();
                    invite.retryInviteJoin();
                }}
            />
        );
    }

    return (
        <LobbyHome
            auth={{
                user,
                token,
                isSessionLoading,
                isAuthenticating,
                onLogin,
                onRegister,
                onLogout,
                onSessionExpired
            }}
            error={error}
            onCreateLobby={createLobby}
            onJoinLobby={invite.joinWithInviteCleanup}
            onClearError={clearError}
            guestInvite={{
                lobbyId: invite.invitedLobbyId,
                isPrompting: invite.shouldPromptGuestInvite,
                dismiss: invite.dismissGuestInvitePrompt
            }}
            onClearInvite={invite.clearPendingInvite}
            quickCreate={quickCreate}
            isRaceConnected={isRaceConnected}
            connectionError={connectionError}
            onReconnectRaceHub={onReconnectRaceHub}
            recommendations={{
                version: recommendationsVersion,
                onStartChallenge: onStartRecommendedChallenge
            }}
        />
    );
}

export default Lobby;
