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
    const [createPhase, setCreatePhase] = useState('idle');
    const [prevUserId, setPrevUserId] = useState(user?.id ?? null);
    const [invitedLobbyId, setInvitedLobbyId] = useState(() => getInvitedLobbyId());
    const [inviteAutoJoinPhase, setInviteAutoJoinPhase] = useState('idle');
    const [invitePromptDismissed, setInvitePromptDismissed] = useState(false);
    const [copiedLobbyId, setCopiedLobbyId] = useState(null);

    const autoJoinRunningRef = useRef(false);
    const queuedCreateRunningRef = useRef(false);
    const copyFeedbackTimeoutRef = useRef(null);

    const currentUserId = user?.id ?? null;

    if (currentUserId !== prevUserId) {
        setPrevUserId(currentUserId);

        if (createPhase === 'waiting') {
            setCreatePhase('idle');
        }

        if (inviteAutoJoinPhase === 'failed') {
            setInviteAutoJoinPhase('idle');
        }
    }

    if (createPhase === 'waiting' && user && isRaceConnected && !lobby) {
        setCreatePhase('queued_in_flight');
    }

    if (
        invitedLobbyId &&
        !lobby &&
        user &&
        !isSessionLoading &&
        !isAuthenticating &&
        isRaceConnected &&
        inviteAutoJoinPhase === 'idle'
    ) {
        setInviteAutoJoinPhase('in_flight');
    }

    const isCreateInFlight = createPhase === 'in_flight' || createPhase === 'queued_in_flight';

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
        if (
            inviteAutoJoinPhase !== 'in_flight' ||
            !invitedLobbyId ||
            !user ||
            autoJoinRunningRef.current
        ) {
            return;
        }

        autoJoinRunningRef.current = true;

        void joinLobby(invitedLobbyId, user.userName)
            .then(joined => {
                if (joined) {
                    clearInvitedLobbyIdFromUrl();
                    setInvitedLobbyId(null);
                    setInviteAutoJoinPhase('idle');
                } else {
                    setInviteAutoJoinPhase('failed');
                }
            })
            .finally(() => {
                autoJoinRunningRef.current = false;
            });
    }, [inviteAutoJoinPhase, invitedLobbyId, joinLobby, user]);

    useEffect(() => {
        if (createPhase !== 'queued_in_flight' || !user || queuedCreateRunningRef.current) {
            return;
        }

        queuedCreateRunningRef.current = true;

        void createLobby(user.userName).finally(() => {
            queuedCreateRunningRef.current = false;
            setCreatePhase('idle');
        });
    }, [createPhase, user, createLobby]);

    useEffect(() => {
        return () => {
            if (copyFeedbackTimeoutRef.current !== null) {
                clearTimeout(copyFeedbackTimeoutRef.current);
            }
        };
    }, []);

    function clearPendingInvite() {
        setInvitedLobbyId(null);
        setInviteAutoJoinPhase('idle');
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
        const isInviteJoinInFlight = inviteAutoJoinPhase === 'in_flight';
        const isInviteJoinFailed = inviteAutoJoinPhase === 'failed';

        return (
            <div key="joining-lobby" className="lobby-card">
                <h2>Joining Lobby</h2>

                <p>
                    {isInviteJoinFailed
                        ? 'Could not join lobby '
                        : isInviteJoinInFlight
                          ? 'Joining lobby '
                          : 'Connecting to lobby '}
                    <code>{invitedLobbyId}</code>
                    {isInviteJoinFailed ? '.' : '...'}
                </p>

                {error && <p className="auth-error">{error}</p>}

                {connectionError && (
                    <p className="auth-error">Unable to connect to the race server. Retrying...</p>
                )}

                <div className="lobby-actions">
                    <button
                        type="button"
                        className="secondary-btn"
                        disabled={isInviteJoinInFlight}
                        onClick={() => {
                            clearError();
                            clearPendingInvite();
                        }}
                    >
                        Cancel
                    </button>

                    {isInviteJoinFailed && (
                        <button
                            type="button"
                            className="primary-btn"
                            onClick={() => {
                                clearError();
                                setInviteAutoJoinPhase('idle');
                            }}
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
                    disabled={isSessionLoading || isAuthenticating || createPhase !== 'idle'}
                    onClick={async () => {
                        clearPendingInvite();

                        if (user) {
                            if (createPhase !== 'idle') {
                                return;
                            }

                            clearError();

                            if (!isRaceConnected) {
                                setCreatePhase('waiting');
                                return;
                            }

                            setCreatePhase('in_flight');

                            try {
                                await createLobby(user.userName);
                            } finally {
                                setCreatePhase('idle');
                            }

                            return;
                        }

                        clearError();
                        setCreateLobbyModalOpen(true);
                    }}
                >
                    {createPhase === 'waiting'
                        ? 'Connecting...'
                        : isCreateInFlight
                          ? 'Creating...'
                          : 'Create Lobby'}
                </button>

                <button
                    className="primary-btn"
                    disabled={isSessionLoading || isAuthenticating || isCreateInFlight}
                    onClick={() => {
                        if (isCreateInFlight) {
                            return;
                        }

                        setCreatePhase('idle');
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
