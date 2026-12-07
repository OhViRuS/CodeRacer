import { useEffect, useRef, useState } from 'react';
import RaceResults from './RaceResults';
import { fetchCodeSnippet } from '../api/codeSnippetsApi';
import SaveStatus from './SaveStatus';
import useSaveRaceResult from '../hooks/useSaveRaceResult';
import useTypingChallenge from '../hooks/useTypingChallenge';
import { updateProgress } from '../api/raceHubApi';

function TypingChallenge({
    language,
    difficulty = null,
    topic = null,
    importedSnippet,
    multiplayerSnippet,
    multiplayerPlayers = [],
    playerProgress = {},
    raceConnection,
    multiplayerFinishedLobby = null,
    multiplayerError = null,
    hasNextSnippet,
    onNextSnippet,
    onExit,
    onLeaveMultiplayer,
    token,
    onSessionExpired
}) {
    const [fetchedSnippet, setFetchedSnippet] = useState(null);
    const [error, setError] = useState(null);
    const progressTimeoutRef = useRef(null);
    const pendingProgressRef = useRef('');

    const snippet = multiplayerSnippet
        ? multiplayerSnippet
        : importedSnippet
            ? { codeText: importedSnippet.code }
            : fetchedSnippet;

    useEffect(() => {
        if (importedSnippet || multiplayerSnippet) {
            return;
        }

        fetchCodeSnippet(language, difficulty, topic)
            .then(data => {
                setFetchedSnippet(data);
            })
            .catch(error => {
                setError(error.message);
            });
    }, [
        language,
        difficulty,
        topic,
        importedSnippet,
        multiplayerSnippet
    ]);

    const {
        typedText,
        mistakes,
        elapsedTime,
        accuracy,
        wpm,
        isCorrectSoFar,
        isCompleted,
        correctCharacters,
        normalizedSnippetText,
        handleTyping,
        resetChallenge
    } = useTypingChallenge(snippet);

    function handleChallengeTyping(event) {
        const value = event.target.value
            .replace(/\r\n/g, '\n')
            .replace(/\r/g, '\n');

        handleTyping(event);

        if (!multiplayerSnippet || !raceConnection) {
            return;
        }

        pendingProgressRef.current = value;

        if (value === normalizedSnippetText) {
            if (progressTimeoutRef.current !== null) {
                clearTimeout(progressTimeoutRef.current);
                progressTimeoutRef.current = null;
            }

            void updateProgress(raceConnection, value)
                .catch(() => {
                    // Progress updates are best-effort.
                });

            return;
        }

        if (progressTimeoutRef.current !== null) {
            return;
        }

        progressTimeoutRef.current = setTimeout(() => {
            progressTimeoutRef.current = null;

            void updateProgress(
                raceConnection,
                pendingProgressRef.current
            ).catch(() => {
                // Progress updates are best-effort.
            });
        }, 150);
    }

    useEffect(() => {
        return () => {
            if (progressTimeoutRef.current !== null) {
                clearTimeout(progressTimeoutRef.current);
                progressTimeoutRef.current = null;
            }
        };
    }, []);

    const displayedMultiplayerPlayers =
        (multiplayerFinishedLobby?.players ?? multiplayerPlayers)
            .map(player => {
                if (multiplayerFinishedLobby) {
                    return player;
                }

                const progress = playerProgress[player.connectionId];

                return progress
                    ? { ...player, ...progress }
                    : player;
            })
            .slice()
            .sort((a, b) => {
                if (a.finishedAt && b.finishedAt) {
                    return new Date(a.finishedAt) - new Date(b.finishedAt);
                }

                if (a.finishedAt) return -1;
                if (b.finishedAt) return 1;

                return b.progressPercentage - a.progressPercentage;
            });

    const currentPlayer = displayedMultiplayerPlayers.find(
        player => player.connectionId === raceConnection?.connectionId
    );
    const displayedWpm = multiplayerSnippet
        ? currentPlayer?.wpm ?? wpm
        : wpm;
    const isReadyToSave = isCompleted && (
        !multiplayerSnippet ||
        Boolean(currentPlayer?.isFinished)
    );

    const saveResult = useSaveRaceResult({
        isCompleted: isReadyToSave,
        snippetId: snippet?.id ?? null,
        elapsedTime,
        wpm: displayedWpm,
        accuracy,
        mistakes,
        token,
        onSessionExpired
    });

    function handleNextSnippet() {
        resetChallenge();
        saveResult.reset();
        onNextSnippet();
    }

    if (error) {
        return (
            <div className="typing-challenge">
                <p className="auth-error">{error}</p>
                <div className="back-to-lobby">
                    <button
                        type="button"
                        className="secondary-btn"
                        onClick={onExit}
                    >
                        Back to Lobby
                    </button>
                </div>
            </div>
        );
    }

    if (!snippet) {
        return <p className="challenge-placeholder">Loading challenge...</p>;
    }
    if (isCompleted) {
        return (
            <div key="results" className="typing-challenge results-screen">
                <h2 className="challenge-title">Race Complete</h2>

                <RaceResults
                    time={elapsedTime}
                    wpm={displayedWpm}
                    accuracy={accuracy}
                    mistakes={mistakes}
                />

                {multiplayerSnippet && (
                    <div className="multiplayer-progress">
                        <h3>
                            {multiplayerFinishedLobby
                                ? 'Final Standings'
                                : 'Players'}
                        </h3>

                        {displayedMultiplayerPlayers.map((player, index) => (
                            <div
                                key={player.connectionId}
                                className="multiplayer-player"
                            >
                                <span>
                                    {multiplayerFinishedLobby
                                        ? `${index + 1}. `
                                        : ''}
                                    {player.userName}
                                </span>

                                <span>
                                    Progress: {Math.round(player.progressPercentage)}%
                                    {' · '}
                                    {Math.round(player.wpm)} WPM
                                    {player.isFinished ? ' · Finished' : ''}
                                </span>
                            </div>
                        ))}
                    </div>
                )}

                <SaveStatus
                    status={saveResult.status}
                    sessionExpired={saveResult.sessionExpired}
                    message={saveResult.message}
                    canRetry={saveResult.canRetry}
                    onRetry={saveResult.retry}
                />

                {importedSnippet && hasNextSnippet ? (
                    <button
                        className="primary-btn"
                        onClick={handleNextSnippet}
                    >
                        Next Snippet
                    </button>
                ) : multiplayerSnippet && !multiplayerFinishedLobby ? (
                    <>
                        <p className="challenge-placeholder">
                            Waiting for other players to finish...
                        </p>

                        {multiplayerError && (
                            <p className="auth-error">
                                {multiplayerError}
                            </p>
                        )}

                        <button
                            className="secondary-btn"
                            onClick={onLeaveMultiplayer}
                        >
                            Leave Lobby
                        </button>
                    </>
                ) : (
                    <button
                        className="primary-btn"
                        onClick={onExit}
                    >
                        Back to Lobby
                    </button>
                )}
            </div>
        );
    }

    return (
        <div key="challenge" className="typing-challenge">
            <h2 className="challenge-title">Typing Challenge</h2>

            {multiplayerSnippet && (
                <div className="multiplayer-progress">
                    <h3>Players</h3>

                    {displayedMultiplayerPlayers.map(player => (
                        <div
                            key={player.connectionId}
                            className="multiplayer-player"
                        >
                            <span>{player.userName}</span>

                            <span>
                                {Math.round(player.progressPercentage)}%
                                {' · '}
                                {Math.round(player.wpm)} WPM
                                {player.isFinished ? ' · Finished' : ''}
                            </span>
                        </div>
                    ))}
                </div>
            )}

            <div className="code-area">
                <p className="section-label">CODE TO TYPE</p>

                <pre className="code-display">
                    {snippet.codeText}
                </pre>

                <div className="progress-section">
                    <div className="progress-labels">
                        <span>START</span>
                        <span>FINISH</span>
                    </div>

                    <div className="progress-track">
                        <div
                            className="progress-fill"
                            style={{
                                width: `${(correctCharacters / normalizedSnippetText.length) * 100}%`
                            }}
                        />

                        <span
                            className="progress-marker"
                            style={{
                                left: `${(correctCharacters / normalizedSnippetText.length) * 100}%`
                            }}
                        >
                            &lt;/&gt;
                        </span>
                    </div>

                    <div className="progress-percentage">
                        {Math.round(
                            (correctCharacters / normalizedSnippetText.length) * 100
                        )}%
                    </div>
                </div>

                <div className="typing-warning-container">
                    {!isCorrectSoFar && (
                        <div className="typing-warning">
                            ✕ Incorrect character
                        </div>
                    )}
                </div>

                <p className="section-label">YOUR INPUT</p>

                <textarea
                    className={`typing-input ${!isCorrectSoFar ? 'typing-input-error' : ''}`}
                    value={typedText}
                    onChange={handleChallengeTyping}
                    onPaste={event => event.preventDefault()}
                    placeholder="Start typing here..."
                    rows={6}
                    disabled={isCompleted}
                    spellCheck={false}
                    autoCorrect="off"
                    autoCapitalize="off"
                    autoComplete="off"
                />
            </div>

            <p>
                Mistakes: {mistakes}
            </p>

            <p>
                Accuracy: {accuracy}%
            </p>

            <p>
                WPM: {wpm}
            </p>

            <p>
                Time: {elapsedTime.toFixed(1)} seconds
            </p>

            {multiplayerSnippet && (
                <>
                    {multiplayerError && (
                        <p className="auth-error">
                            {multiplayerError}
                        </p>
                    )}

                    <div className="lobby-actions">
                        <button
                            type="button"
                            className="secondary-btn"
                            onClick={onLeaveMultiplayer}
                        >
                            Leave Race
                        </button>
                    </div>
                </>
            )}
        </div>
    );
}

export default TypingChallenge;
