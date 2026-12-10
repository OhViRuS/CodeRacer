import './App.css';
import { useCallback, useState } from 'react';
import TypingChallenge from './components/TypingChallenge';
import Lobby from './components/Lobby';
import { useAuth } from './hooks/useAuth';
import { useRaceHub } from './hooks/useRaceHub';
import useRaceEvents from './hooks/useRaceEvents';
import useLobby from './hooks/useLobby';
import ProfilePanel from './components/ProfilePanel';
import LeaderboardSection from './components/LeaderboardSection';
import useSnippetById from './hooks/useSnippetById';

function App() {
    const [gameLanguage, setGameLanguage] = useState(null);
    const [importedSnippets, setImportedSnippets] = useState([]);
    const [currentSnippetIndex, setCurrentSnippetIndex] = useState(0);
    const [isProfileOpen, setIsProfileOpen] = useState(false);
    const [wasGameStarted, setWasGameStarted] = useState(false);
    const [recommendedSnippetId, setRecommendedSnippetId] = useState(null);
    const [recommendationsVersion, setRecommendationsVersion] = useState(0);

    const {
        user,
        token,
        isSessionLoading,
        isAuthenticating,
        login,
        register,
        logout
    } = useAuth();

    const {
        connection: raceConnection,
        isConnected: isRaceConnected,
        connectionError
    } = useRaceHub(token);

    const lobbyState = useLobby(raceConnection);

    const {
        gameStarted,
        gameFinished,
        playerProgress,
        raceVersion,
        clearGameStarted
    } = useRaceEvents(raceConnection);

    const handleResultSaved = useCallback(() => {
        setRecommendationsVersion(version => version + 1);
    }, []);

    const {
        snippet: recommendedSnippet,
        error: recommendedSnippetError,
        isLoading: isRecommendedSnippetLoading
    } = useSnippetById(recommendedSnippetId);

    if (Boolean(gameStarted) !== wasGameStarted) {
        setWasGameStarted(Boolean(gameStarted));

        if (gameStarted) {
            setIsProfileOpen(false);
            setRecommendedSnippetId(null);
        }
    }

    function handleStartImportedChallenge(language, snippets) {
        setImportedSnippets(snippets);
        setCurrentSnippetIndex(0);
        setGameLanguage(language);
    }

    function handleNextSnippet() {
        setCurrentSnippetIndex(index => index + 1);
    }

    async function handleLeaveMultiplayer() {
        const left = await lobbyState.leaveLobby();

        if (left) {
            clearGameStarted();
        }
    }

    const importedSnippet =
        importedSnippets[currentSnippetIndex] ?? null;
    const hasNextSnippet =
        importedSnippets.length > 0 &&
        currentSnippetIndex < importedSnippets.length - 1;

    if (gameStarted) {
        return (
            <div className="center-container">
                <h1 className="brand">CodeRacer</h1>

                <TypingChallenge
                    key={raceVersion}
                    multiplayerSnippet={gameStarted.snippet}
                    multiplayerPlayers={
                        lobbyState.lobby?.players ?? gameStarted.lobby.players
                    }
                    playerProgress={playerProgress}
                    raceConnection={raceConnection}
                    multiplayerFinishedLobby={gameFinished}
                    multiplayerError={lobbyState.error}
                    token={token}
                    onSessionExpired={logout}
                    onResultSaved={handleResultSaved}
                    onExit={clearGameStarted}
                    onLeaveMultiplayer={handleLeaveMultiplayer}
                />
            </div>
        );
    }

    if (recommendedSnippetId) {
        return (
            <div className="center-container">
                <h1 className="brand">CodeRacer</h1>

                {isRecommendedSnippetLoading || recommendedSnippetError ? (
                    <div className="typing-challenge">
                        {recommendedSnippetError ? (
                            <p className="auth-error">
                                {recommendedSnippetError}
                            </p>
                        ) : (
                            <p className="challenge-placeholder">
                                Loading challenge...
                            </p>
                        )}

                        <div className="back-to-lobby">
                            <button
                                type="button"
                                className="secondary-btn"
                                onClick={() => setRecommendedSnippetId(null)}
                            >
                                Back to Lobby
                            </button>
                        </div>
                    </div>
                ) : (
                    <TypingChallenge
                        key={recommendedSnippetId}
                        codeSnippet={recommendedSnippet}
                        token={token}
                        onSessionExpired={logout}
                        onResultSaved={handleResultSaved}
                        onExit={() => setRecommendedSnippetId(null)}
                    />
                )}
            </div>
        );
    }

    if (gameLanguage) {
        return (
            <div className="center-container">
                <h1 className="brand">CodeRacer</h1>

                <TypingChallenge
                    language={gameLanguage}
                    importedSnippet={importedSnippet}
                    hasNextSnippet={hasNextSnippet}
                    onNextSnippet={handleNextSnippet}
                    token={token}
                    onSessionExpired={logout}
                    onResultSaved={handleResultSaved}
                    onExit={() => {
                        setGameLanguage(null);
                        setImportedSnippets([]);
                        setCurrentSnippetIndex(0);
                    }}
                />
            </div>
        );
    }

    return (
        <div className="center-container">
            <div className="top-right-actions">
                <LeaderboardSection />
                {user && (
                    <button
                        className="profile-menu-button"
                        type="button"
                        onClick={() => setIsProfileOpen(true)}
                    >
                        {user.userName}'s profile
                    </button>
                )}
            </div>
            <h1 className="brand">CodeRacer</h1>

            <p className="tagline">
                Become the fastest coder.
            </p>

            <p className="hero-description">
                Practice real code snippets, improve your typing speed,
                and race against other programmers.
            </p>

            <Lobby
                onStartImportedChallenge={handleStartImportedChallenge}
                onStartRecommendedChallenge={setRecommendedSnippetId}
                recommendationsVersion={recommendationsVersion}
                user={user}
                token={token}
                onSessionExpired={logout}
                isSessionLoading={isSessionLoading}
                isAuthenticating={isAuthenticating}
                onLogin={login}
                onRegister={register}
                onLogout={logout}
                raceConnection={raceConnection}
                isRaceConnected={isRaceConnected}
                connectionError={connectionError}
                lobbyState={lobbyState}
            />
            {isProfileOpen && (
                <ProfilePanel
                    token={token}
                    onClose={() => setIsProfileOpen(false)}
                    onSessionExpired={logout}
                    onLogout={() => {
                        setIsProfileOpen(false);
                        logout();
                    }}
                />
            )}
        </div>
    );
}

export default App;
