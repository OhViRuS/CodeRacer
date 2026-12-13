import { useEffect, useRef, useState } from 'react';
import CodeSnippetDisplay from './CodeSnippetDisplay';
import CreateLobbyModal from './CreateLobbyModal';
import JoinLobbyModal from './JoinLobbyModal';
import CloseLobbyModal from './CloseLobbyModal';
import SourceFileImport from './SourceFileImport';
import useLanguage from '../hooks/useLanguage';
import AuthPanel from './AuthPanel';
import Recommendations from './Recommendations';
import {
    buildLobbyInviteUrl,
    clearInvitedLobbyIdFromUrl,
    copyTextToClipboard,
    getInvitedLobbyId
} from '../utils/lobbyInvite';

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
    const [isCreatingLobby, setIsCreatingLobby] = useState(false);
    const [pendingCreateLobby, setPendingCreateLobby] = useState(false);
    const [prevUserId, setPrevUserId] = useState(user?.id ?? null);
    const [invitedLobbyId, setInvitedLobbyId] = useState(() => getInvitedLobbyId());
    const [invitePromptDismissed, setInvitePromptDismissed] = useState(false);
    const [copiedLobbyId, setCopiedLobbyId] = useState(null);

    const autoJoinAttemptedRef = useRef(null);
    const pendingCreateRunningRef = useRef(false);
    const copyFeedbackTimeoutRef = useRef(null);

    const currentUserId = user?.id ?? null;

    if (currentUserId !== prevUserId) {
        setPrevUserId(currentUserId);
        setPendingCreateLobby(false);
    }

    const canAutoJoinInvitedLobby = Boolean(
        invitedLobbyId &&
        !lobby &&
        user &&
        !isSessionLoading &&
        !isAuthenticating &&
        isRaceConnected
    );

    const shouldPromptGuestInvite = Boolean(
        invitedLobbyId &&
        !invitePromptDismissed &&
        !lobby &&
        !user &&
        !isSessionLoading &&
        !isAuthenticating
    );

    const isPreparingInviteJoin = Boolean(
        invitedLobbyId && !lobby && ((!invitePromptDismissed && isSessionLoading) || Boolean(user))
    );

    const isJoinLobbyModalOpen = joinLobbyModalOpen || shouldPromptGuestInvite;

    useEffect(() => {
        if (!canAutoJoinInvitedLobby || autoJoinAttemptedRef.current === invitedLobbyId) {
            return;
        }

        autoJoinAttemptedRef.current = invitedLobbyId;
        clearInvitedLobbyIdFromUrl();

        void joinLobby(invitedLobbyId, user.userName).finally(() => {
            setInvitedLobbyId(null);
        });
    }, [canAutoJoinInvitedLobby, invitedLobbyId, joinLobby, user]);

    useEffect(() => {
        if (
            !pendingCreateLobby ||
            !user ||
            !isRaceConnected ||
            lobby ||
            pendingCreateRunningRef.current
        ) {
            return;
        }

        pendingCreateRunningRef.current = true;

        void createLobby(user.userName).finally(() => {
            pendingCreateRunningRef.current = false;
            setPendingCreateLobby(false);
        });
    }, [pendingCreateLobby, user, isRaceConnected, lobby, createLobby]);

    useEffect(() => {
        return () => {
            if (copyFeedbackTimeoutRef.current !== null) {
                clearTimeout(copyFeedbackTimeoutRef.current);
            }
        };
    }, []);

    function clearPendingInvite() {
        setInvitedLobbyId(null);
        setInvitePromptDismissed(false);
        clearInvitedLobbyIdFromUrl();
    }

    async function handleJoinLobby(lobbyId, playerName) {
        const joined = await joinLobby(lobbyId, playerName);

        if (joined) {
            clearPendingInvite();
        }

        return joined;
    }

    async function handleCopyInviteLink(lobbyId) {
        const copied = await copyTextToClipboard(buildLobbyInviteUrl(lobbyId));

        if (!copied) {
            return;
        }

        setCopiedLobbyId(lobbyId);

        if (copyFeedbackTimeoutRef.current !== null) {
            clearTimeout(copyFeedbackTimeoutRef.current);
        }

        copyFeedbackTimeoutRef.current = setTimeout(() => {
            setCopiedLobbyId(null);
            copyFeedbackTimeoutRef.current = null;
        }, 2000);
    }

    if (lobby) {
        const isLinkCopied = copiedLobbyId === lobby.id;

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
                                isLinkCopied
                                    ? 'secondary-btn lobby-copy-btn copied'
                                    : 'secondary-btn lobby-copy-btn'
                            }
                            onClick={() => void handleCopyInviteLink(lobby.id)}
                        >
                            {isLinkCopied ? 'Copied Link!' : 'Copy Invite Link'}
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

    if (isPreparingInviteJoin) {
        return (
            <div key="joining-lobby" className="lobby-card">
                <h2>Joining Lobby</h2>

                <p>
                    {isRaceConnected && user ? 'Joining lobby ' : 'Connecting to lobby '}
                    <code>{invitedLobbyId}</code>...
                </p>

                {connectionError && (
                    <p className="auth-error">Unable to connect to the race server. Retrying...</p>
                )}

                <div className="lobby-actions">
                    <button
                        type="button"
                        className="secondary-btn"
                        disabled={canAutoJoinInvitedLobby}
                        onClick={() => {
                            clearError();
                            clearPendingInvite();
                        }}
                    >
                        Cancel
                    </button>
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
                    disabled={
                        isSessionLoading ||
                        isAuthenticating ||
                        isCreatingLobby ||
                        pendingCreateLobby
                    }
                    onClick={async () => {
                        clearPendingInvite();

                        if (user) {
                            if (isCreatingLobby || pendingCreateLobby) {
                                return;
                            }

                            clearError();

                            if (!isRaceConnected) {
                                setPendingCreateLobby(true);
                                return;
                            }

                            setIsCreatingLobby(true);

                            try {
                                await createLobby(user.userName);
                            } finally {
                                setIsCreatingLobby(false);
                            }

                            return;
                        }

                        clearError();
                        setCreateLobbyModalOpen(true);
                    }}
                >
                    {pendingCreateLobby && !isRaceConnected
                        ? 'Connecting...'
                        : isCreatingLobby || pendingCreateLobby
                          ? 'Creating...'
                          : 'Create Lobby'}
                </button>

                <button
                    className="primary-btn"
                    disabled={isSessionLoading || isAuthenticating || isCreatingLobby}
                    onClick={() => {
                        setPendingCreateLobby(false);
                        clearPendingInvite();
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

                    if (shouldPromptGuestInvite) {
                        if (hadError) {
                            clearPendingInvite();
                        } else {
                            setInvitePromptDismissed(true);
                        }
                    }
                }}
                onJoin={handleJoinLobby}
                userName={user?.userName}
                serverError={error}
                initialLobbyId={shouldPromptGuestInvite ? invitedLobbyId : ''}
                isInvite={shouldPromptGuestInvite}
                isConnected={isRaceConnected}
            />
        </div>
    );
}

export default Lobby;
