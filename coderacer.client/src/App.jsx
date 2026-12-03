import './App.css';
import { useState } from 'react';
import TypingChallenge from './components/TypingChallenge';
import Lobby from './components/Lobby';
import { useAuth } from './hooks/useAuth';
import { useRaceHub } from './hooks/useRaceHub';
import useRaceEvents from './hooks/useRaceEvents';
import useLobby from './hooks/useLobby';

function App() {
    const [gameLanguage, setGameLanguage] = useState(null);
    const [gameDifficulty, setGameDifficulty] = useState(null);
    const [gameTopic, setGameTopic] = useState(null);
    const [importedSnippets, setImportedSnippets] = useState([]);
    const [currentSnippetIndex, setCurrentSnippetIndex] = useState(0);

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
        isConnected: isRaceConnected
    } = useRaceHub(token);

    const lobbyState = useLobby(raceConnection);

    const {
        gameStarted,
        gameFinished,
        playerProgress,
        raceVersion,
        clearGameStarted
    } = useRaceEvents(raceConnection);

    function handleStartImportedChallenge(language, snippets) {
        setImportedSnippets(snippets);
        setCurrentSnippetIndex(0);
        setGameLanguage(language);
        setGameDifficulty(null);
        setGameTopic(null);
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
                    isMultiplayerRaceFinished={Boolean(gameFinished)}
                    token={token}
                    onSessionExpired={logout}
                    onExit={clearGameStarted}
                    onLeaveMultiplayer={handleLeaveMultiplayer}
                />
            </div>
        );
    }

    if (gameLanguage) {
        return (
            <div className="center-container">
                <h1 className="brand">CodeRacer</h1>

                <TypingChallenge
                    language={gameLanguage}
                    difficulty={gameDifficulty}
                    topic={gameTopic}
                    importedSnippet={importedSnippet}
                    hasNextSnippet={hasNextSnippet}
                    onNextSnippet={handleNextSnippet}
                    token={token}
                    onSessionExpired={logout}
                    onExit={() => {
                        setGameLanguage(null);
                        setGameDifficulty(null);
                        setGameTopic(null);
                        setImportedSnippets([]);
                        setCurrentSnippetIndex(0);
                    }}
                />
            </div>
        );
    }

    return (
        <div className="center-container">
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
                lobbyState={lobbyState}
            />
        </div>
    );
}

export default App;
