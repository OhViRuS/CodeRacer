import './App.css';
import { useCallback, useState } from 'react';
import TypingChallenge from './components/TypingChallenge';
import Lobby from './components/Lobby';
import ChallengeScreen from './components/ChallengeScreen';
import RecommendedChallenge from './components/RecommendedChallenge';
import { useAuth } from './hooks/useAuth';
import { useRaceHub } from './hooks/useRaceHub';
import useRaceEvents from './hooks/useRaceEvents';
import useLobby from './hooks/useLobby';
import useImportedChallenge from './hooks/useImportedChallenge';
import useRecommendedChallenge from './hooks/useRecommendedChallenge';
import ProfilePanel from './components/ProfilePanel';
import LeaderboardSection from './components/LeaderboardSection';
import PlayerSearch from './components/PlayerSearch';
import useLobbyChatSession from './hooks/useLobbyChatSession';

// Connects the app's state and picks the screen. A multiplayer race always wins; otherwise a
// recommended challenge, then an imported one, then the lobby. Each kind of challenge keeps its
// own state in a hook (useRaceEvents, useRecommendedChallenge, useImportedChallenge).
function App() {
    const [viewedProfile, setViewedProfile] = useState(null);
    const [wasGameStarted, setWasGameStarted] = useState(false);
    const [recommendationsVersion, setRecommendationsVersion] = useState(0);

    const { user, token, isSessionLoading, isAuthenticating, login, register, logout } = useAuth();

    const {
        connection: raceConnection,
        isConnected: isRaceConnected,
        connectionError,
        reconnectNow: reconnectRaceHub
    } = useRaceHub(token);

    const lobbyState = useLobby(raceConnection);

    const { gameStarted, gameFinished, playerProgress, raceVersion, clearGameStarted } =
        useRaceEvents(raceConnection);

    const importedChallenge = useImportedChallenge();
    const recommendedChallenge = useRecommendedChallenge();

    const lobbyChatSession = useLobbyChatSession({
        connection: raceConnection,
        lobbyId: lobbyState.lobby?.id,
        isVisible:
            Boolean(lobbyState.lobby) &&
            !gameStarted &&
            !recommendedChallenge.isActive &&
            !importedChallenge.isActive
    });

    const handleResultSaved = useCallback(() => {
        setRecommendationsVersion(version => version + 1);
    }, []);

    const handleCloseProfile = useCallback(() => {
        setViewedProfile(null);
    }, []);

    const handleSelectPlayer = useCallback(
        (userId, userName) => {
            if (!userId) {
                return;
            }

            if (user && user.id === userId) {
                setViewedProfile({ mode: 'self' });
                return;
            }

            setViewedProfile({ mode: 'player', userId, userName });
        },
        [user]
    );

    // When a multiplayer race starts, it replaces whatever was open.
    if (Boolean(gameStarted) !== wasGameStarted) {
        setWasGameStarted(Boolean(gameStarted));

        if (gameStarted) {
            setViewedProfile(null);
            recommendedChallenge.exit();
            importedChallenge.exit();
        }
    }

    async function handleLeaveMultiplayer() {
        const left = await lobbyState.leaveLobby();

        if (left) {
            clearGameStarted();
        }
    }

    const sessionProps = {
        token,
        onSessionExpired: logout,
        onResultSaved: handleResultSaved
    };

    if (gameStarted) {
        return (
            <ChallengeScreen>
                <TypingChallenge
                    key={raceVersion}
                    multiplayerSnippet={gameStarted.snippet}
                    multiplayerPlayers={lobbyState.lobby?.players ?? gameStarted.lobby.players}
                    playerProgress={playerProgress}
                    raceConnection={raceConnection}
                    multiplayerFinishedLobby={gameFinished}
                    multiplayerError={lobbyState.error}
                    {...sessionProps}
                    onExit={clearGameStarted}
                    onLeaveMultiplayer={handleLeaveMultiplayer}
                />
            </ChallengeScreen>
        );
    }

    if (recommendedChallenge.isActive) {
        return (
            <ChallengeScreen>
                <RecommendedChallenge challenge={recommendedChallenge} {...sessionProps} />
            </ChallengeScreen>
        );
    }

    if (importedChallenge.isActive) {
        return (
            <ChallengeScreen>
                <TypingChallenge
                    language={importedChallenge.language}
                    importedSnippet={importedChallenge.currentSnippet}
                    hasNextSnippet={importedChallenge.hasNextSnippet}
                    onNextSnippet={importedChallenge.next}
                    {...sessionProps}
                    onExit={importedChallenge.exit}
                />
            </ChallengeScreen>
        );
    }

    return (
        <div className="center-container">
            <div className="top-right-actions">
                <LeaderboardSection onSelectPlayer={handleSelectPlayer} />
                <PlayerSearch onSelectPlayer={handleSelectPlayer} />
                {user && (
                    <button
                        className="profile-menu-button"
                        type="button"
                        onClick={() => setViewedProfile({ mode: 'self' })}
                    >
                        {user.userName}'s profile
                    </button>
                )}
            </div>
            <h1 className="brand">CodeRacer</h1>

            <p className="tagline">Become the fastest coder.</p>

            <p className="hero-description">
                Practice real code snippets, improve your typing speed, and race against other
                programmers.
            </p>

            <Lobby
                onStartImportedChallenge={importedChallenge.start}
                onStartRecommendedChallenge={recommendedChallenge.start}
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
                onReconnectRaceHub={reconnectRaceHub}
                lobbyState={lobbyState}
                lobbyChatSession={lobbyChatSession}
                onSelectPlayer={handleSelectPlayer}
            />
            {viewedProfile && (
                <ProfilePanel
                    key={viewedProfile.mode === 'self' ? 'self' : viewedProfile.userId}
                    token={viewedProfile.mode === 'self' ? token : null}
                    userId={viewedProfile.mode === 'player' ? viewedProfile.userId : null}
                    initialUserName={
                        viewedProfile.mode === 'player' ? viewedProfile.userName : user?.userName
                    }
                    onClose={handleCloseProfile}
                    onSessionExpired={logout}
                    onLogout={() => {
                        setViewedProfile(null);
                        logout();
                    }}
                />
            )}
        </div>
    );
}

export default App;
