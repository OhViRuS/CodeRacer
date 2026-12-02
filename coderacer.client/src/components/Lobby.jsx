import { useState } from 'react';
import CodeSnippetDisplay from './CodeSnippetDisplay';
import CreateLobbyModal from './CreateLobbyModal';
import JoinLobbyModal from './JoinLobbyModal';
import CloseLobbyModal from './CloseLobbyModal';
import SourceFileImport from './SourceFileImport';
import useLanguage from '../hooks/useLanguage';
import AuthPanel from './AuthPanel';
import StatisticsSection from './StatisticsSection';
import LeaderboardSection from './LeaderboardSection';

function Lobby({
    onStartImportedChallenge,
    user,
    token,
    onSessionExpired,
    isSessionLoading,
    isAuthenticating,
    onLogin,
    onRegister,
    onLogout,
    raceConnection,
    isRaceConnected,
    lobbyState
}) {
    const {
        lobby,
        error,
        createLobby,
        joinLobby,
        closeLobby,
        leaveLobby,
        startGame,
        clearError
    } = lobbyState;

    const isHost =
        lobby?.hostConnectionId === raceConnection?.connectionId;
    const { selectedLanguage, selectLanguage } = useLanguage();

    const [selectedDifficulty, setSelectedDifficulty] = useState(null);
    const [selectedTopic, setSelectedTopic] = useState(null);
    const [hasSnippet, setHasSnippet] = useState(false);

    const [createLobbyModalOpen, setCreateLobbyModalOpen] = useState(false);
    const [joinLobbyModalOpen, setJoinLobbyModalOpen] = useState(false);
    const [closeLobbyModalOpen, setCloseLobbyModalOpen] = useState(false);

    if (lobby) {
        return (
            <>
                <div key="lobby" className="lobby-card">
                    <h2>Lobby</h2>

                    <p>
                        <strong>ID:</strong> {lobby.id}
                    </p>

                    <p>
                        <strong>Host:</strong> {lobby.hostUserName}
                    </p>

                    <p>
                        <strong>Players:</strong>
                    </p>

                    <ul>
                        {lobby.players.map(player => (
                            <li key={player.connectionId}>
                                {player.userName}
                            </li>
                        ))}
                    </ul>

                    {error && (
                        <p className="auth-error">
                            {error}
                        </p>
                    )}

                    {isHost && (
                        <CodeSnippetDisplay
                            selectedLanguage={selectedLanguage}
                            onLanguageSelected={selectLanguage}
                            selectedDifficulty={selectedDifficulty}
                            onDifficultySelected={setSelectedDifficulty}
                            selectedTopic={selectedTopic}
                            onTopicSelected={setSelectedTopic}
                            onSnippetLoaded={setHasSnippet}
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
                                    onClick={() =>
                                        startGame(
                                            selectedLanguage,
                                            selectedDifficulty,
                                            selectedTopic
                                        )
                                    }
                                    disabled={!selectedLanguage || !hasSnippet}
                                >
                                    Start Game
                                </button>
                            </>
                        ) : (
                            <button
                                className="secondary-btn"
                                onClick={leaveLobby}
                            >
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

                {user && <StatisticsSection user={user} token={token} onSessionExpired={onSessionExpired} />}

                <LeaderboardSection />

                <SourceFileImport onStartChallenge={onStartImportedChallenge} />
            </>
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

            {user && <StatisticsSection user={user} token={token} onSessionExpired={onSessionExpired} />}

            <LeaderboardSection />

            {error && !createLobbyModalOpen && !joinLobbyModalOpen && (
                <p className="auth-error">
                    {error}
                </p>
            )}

            <div className="button-container">
                <button
                    className="primary-btn"
                    disabled={
                        isSessionLoading ||
                        isAuthenticating ||
                        !isRaceConnected
                    }
                    onClick={() => {
                        if (user) {
                            createLobby(user.userName);
                            return;
                        }

                        setCreateLobbyModalOpen(true);
                    }}
                >
                    Create Lobby
                </button>

                <button
                    className="primary-btn"
                    disabled={
                        isSessionLoading ||
                        isAuthenticating ||
                        !isRaceConnected
                    }
                    onClick={() => setJoinLobbyModalOpen(true)}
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
            />

            <JoinLobbyModal
                isOpen={joinLobbyModalOpen}
                onClose={() => {
                    clearError();
                    setJoinLobbyModalOpen(false);
                }}
                onJoin={joinLobby}
                userName={user?.userName}
                serverError={error}
            />
        </div>
    );
}

export default Lobby;
