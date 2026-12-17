import { useState } from 'react';
import CodeSnippetDisplay from './CodeSnippetDisplay';
import CreateLobbyModal from './CreateLobbyModal';
import JoinLobbyModal from './JoinLobbyModal';
import CloseLobbyModal from './CloseLobbyModal';
import SourceFileImport from './SourceFileImport';
import useLanguage from '../hooks/useLanguage';
import useLobbyInvite from '../hooks/useLobbyInvite';
import useQueuedAction from '../hooks/useQueuedAction';
import AuthPanel from './AuthPanel';
import Recommendations from './Recommendations';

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
    lobbyState
}) {
    const { lobby, error, createLobby, joinLobby, closeLobby, leaveLobby, startGame, clearError } =
        lobbyState;

    const isHost = lobby?.hostConnectionId === raceConnection?.connectionId;
    const { selectedLanguage, selectLanguage } = useLanguage();

    const [selectedDifficulty, setSelectedDifficulty] = useState(null);
    const [selectedTopic, setSelectedTopic] = useState(null);
    const [previewSnippetId, setPreviewSnippetId] = useState(null);

    const [createLobbyModalOpen, setCreateLobbyModalOpen] = useState(false);
    const [joinLobbyModalOpen, setJoinLobbyModalOpen] = useState(false);
    const [closeLobbyModalOpen, setCloseLobbyModalOpen] = useState(false);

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

    const isJoinLobbyModalOpen = joinLobbyModalOpen || invite.shouldPromptGuestInvite;

    if (lobby) {
        return (
            <>
                <div key="lobby" className="lobby-card">
                    <h2>Lobby</h2>

                    <div className="lobby-invite-row">
                        <p className="lobby-id-text">
                            <strong>ID:</strong> <code>{lobby.id}</code>
                        </p>

                        <button
                            type="button"
                            className={
                                invite.isLinkCopied
                                    ? 'secondary-btn lobby-copy-btn copied'
                                    : 'secondary-btn lobby-copy-btn'
                            }
                            onClick={() => void invite.copyInviteLink(lobby.id)}
                        >
                            {invite.isLinkCopied ? 'Copied Link!' : 'Copy Invite Link'}
                        </button>
                    </div>

                    <p>
                        <strong>Host:</strong> {lobby.hostUserName}
                    </p>

                    <p>
                        <strong>Players:</strong>
                    </p>

                    <ul>
                        {lobby.players.map(player => (
                            <li key={player.connectionId}>{player.userName}</li>
                        ))}
                    </ul>

                    {error && <p className="auth-error">{error}</p>}

                    {isHost && (
                        <CodeSnippetDisplay
                            key={lobby.id}
                            selectedLanguage={selectedLanguage}
                            onLanguageSelected={selectLanguage}
                            selectedDifficulty={selectedDifficulty}
                            onDifficultySelected={setSelectedDifficulty}
                            selectedTopic={selectedTopic}
                            onTopicSelected={setSelectedTopic}
                            onSnippetLoaded={setPreviewSnippetId}
                        />
                    )}

                    <div className="lobby-actions">
                        {isHost ? (
                            <>
                                <button
                                    className="secondary-btn"
                                    onClick={() => setCloseLobbyModalOpen(true)}
                                >
                                    Close Lobby
                                </button>

                                <button
                                    className="primary-btn"
                                    onClick={() => startGame(previewSnippetId)}
                                    disabled={!previewSnippetId}
                                >
                                    Start Game
                                </button>
                            </>
                        ) : (
                            <button className="secondary-btn" onClick={leaveLobby}>
                                Leave Lobby
                            </button>
                        )}
                    </div>

                    {isHost && (
                        <CloseLobbyModal
                            isOpen={closeLobbyModalOpen}
                            onClose={() => setCloseLobbyModalOpen(false)}
                            onConfirm={closeLobby}
                        />
                    )}
                </div>

                <SourceFileImport onStartChallenge={onStartImportedChallenge} />
            </>
        );
    }

    if (invite.isPreparingInviteJoin) {
        return (
            <div key="joining-lobby" className="lobby-card">
                <h2>Joining Lobby</h2>

                <p>
                    {invite.isInviteJoinFailed
                        ? 'Could not join lobby '
                        : invite.isInviteJoinInFlight
                          ? 'Joining lobby '
                          : 'Connecting to lobby '}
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
                        <button
                            type="button"
                            className="primary-btn"
                            onClick={invite.retryInviteJoin}
                        >
                            Retry
                        </button>
                    )}
                </div>
            </div>
        );
    }

    return (
        <div key="landing" className="screen-enter">
            <AuthPanel
                user={user}
                isLoading={isSessionLoading}
                onLogin={onLogin}
                onRegister={onRegister}
                onLogout={onLogout}
            />

            {connectionError && (
                <p className="auth-error">Unable to connect to the race server. Retrying...</p>
            )}

            {error && !createLobbyModalOpen && !isJoinLobbyModalOpen && (
                <p className="auth-error">{error}</p>
            )}

            <div className="button-container">
                <button
                    className="primary-btn"
                    disabled={isSessionLoading || isAuthenticating || quickCreate.isBusy}
                    onClick={() => {
                        invite.clearPendingInvite();
                        clearError();

                        if (user) {
                            void quickCreate.run(user.userName);
                            return;
                        }

                        setCreateLobbyModalOpen(true);
                    }}
                >
                    {quickCreate.isWaitingForConnection
                        ? 'Connecting...'
                        : quickCreate.isBusy
                          ? 'Creating...'
                          : 'Create Lobby'}
                </button>

                <button
                    className="primary-btn"
                    disabled={isSessionLoading || isAuthenticating || quickCreate.isInFlight}
                    onClick={() => {
                        if (quickCreate.isInFlight) {
                            return;
                        }

                        quickCreate.cancel();
                        invite.clearPendingInvite();
                        clearError();
                        setJoinLobbyModalOpen(true);
                    }}
                >
                    Join Lobby
                </button>
            </div>

            <CreateLobbyModal
                isOpen={createLobbyModalOpen}
                onClose={() => {
                    clearError();
                    setCreateLobbyModalOpen(false);
                }}
                onCreate={createLobby}
                serverError={error}
                isConnected={isRaceConnected}
            />

            {user && token && !isSessionLoading && (
                <Recommendations
                    key={recommendationsVersion}
                    token={token}
                    onStartChallenge={onStartRecommendedChallenge}
                    onSessionExpired={onSessionExpired}
                />
            )}

            <JoinLobbyModal
                isOpen={isJoinLobbyModalOpen}
                onClose={() => {
                    const hadError = Boolean(error);
                    clearError();
                    setJoinLobbyModalOpen(false);

                    if (invite.shouldPromptGuestInvite) {
                        invite.dismissGuestInvitePrompt(hadError);
                    }
                }}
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

export default Lobby;
