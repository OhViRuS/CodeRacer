import RaceResults from './RaceResults';
import StatCard from './StatCard';
import SaveStatus from './SaveStatus';
import MultiplayerStandings from './MultiplayerStandings';
import TypingProgressBar from './TypingProgressBar';
import useChallengeSnippet from '../hooks/useChallengeSnippet';
import useMultiplayerResult from '../hooks/useMultiplayerResult';
import useRaceProgressSender from '../hooks/useRaceProgressSender';
import useSaveRaceResult from '../hooks/useSaveRaceResult';
import useTypingChallenge from '../hooks/useTypingChallenge';

// One typing challenge: single player, imported code, a recommended snippet or a multiplayer race.
// This component only puts the screen together. Each rule lives in its own hook:
// which snippet to type (useChallengeSnippet), typing and scoring (useTypingChallenge),
// sending multiplayer progress (useRaceProgressSender), the multiplayer standings and when to
// save (useMultiplayerResult), and saving the result (useSaveRaceResult).
function TypingChallenge({
    language,
    difficulty = null,
    topic = null,
    codeSnippet = null,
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
    onSessionExpired,
    onResultSaved
}) {
    const isMultiplayer = Boolean(multiplayerSnippet);

    const { snippet, error } = useChallengeSnippet({
        language,
        difficulty,
        topic,
        codeSnippet,
        importedSnippet,
        multiplayerSnippet
    });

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

    const sendProgress = useRaceProgressSender(
        isMultiplayer ? raceConnection : null,
        normalizedSnippetText
    );

    const { standings, displayedWpm, isReadyToSave, resetSaveFallback } = useMultiplayerResult({
        isMultiplayer,
        players: multiplayerPlayers,
        playerProgress,
        finishedLobby: multiplayerFinishedLobby,
        connectionId: raceConnection?.connectionId,
        isCompleted,
        localWpm: wpm
    });

    const saveResult = useSaveRaceResult({
        isCompleted: isReadyToSave,
        snippetId: snippet?.id ?? null,
        elapsedTime,
        wpm: displayedWpm,
        accuracy,
        mistakes,
        token,
        onSessionExpired,
        onResultSaved
    });

    function handleChallengeTyping(event) {
        handleTyping(event);
        sendProgress(event.target.value.replace(/\r\n/g, '\n').replace(/\r/g, '\n'));
    }

    function handleNextSnippet() {
        resetChallenge();
        resetSaveFallback();
        saveResult.reset();
        onNextSnippet();
    }

    if (error) {
        return (
            <div className="typing-challenge">
                <p className="auth-error">{error}</p>
                <div className="back-to-lobby">
                    <button type="button" className="secondary-btn" onClick={onExit}>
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

                {isMultiplayer && (
                    <MultiplayerStandings
                        title={multiplayerFinishedLobby ? 'Final Standings' : 'Players'}
                        players={standings}
                        showPositions={Boolean(multiplayerFinishedLobby)}
                    />
                )}

                <SaveStatus
                    status={saveResult.status}
                    sessionExpired={saveResult.sessionExpired}
                    message={saveResult.message}
                    canRetry={saveResult.canRetry}
                    onRetry={saveResult.retry}
                />

                {importedSnippet && hasNextSnippet ? (
                    <button className="primary-btn" onClick={handleNextSnippet}>
                        Next Snippet
                    </button>
                ) : isMultiplayer && !multiplayerFinishedLobby ? (
                    <>
                        <p className="challenge-placeholder">
                            Waiting for other players to finish...
                        </p>

                        {multiplayerError && <p className="auth-error">{multiplayerError}</p>}

                        <button className="secondary-btn" onClick={onLeaveMultiplayer}>
                            Leave Lobby
                        </button>
                    </>
                ) : (
                    <button className="primary-btn" onClick={onExit}>
                        Back to Lobby
                    </button>
                )}
            </div>
        );
    }

    return (
        <div key="challenge" className="typing-challenge">
            <h2 className="challenge-title">Typing Challenge</h2>

            {isMultiplayer && <MultiplayerStandings title="Players" players={standings} />}

            <div className="code-area">
                <p className="section-label">CODE TO TYPE</p>

                <pre className="code-display">{snippet.codeText}</pre>

                <TypingProgressBar
                    correctCharacters={correctCharacters}
                    totalCharacters={normalizedSnippetText.length}
                />

                <div className="typing-warning-container">
                    {!isCorrectSoFar && <div className="typing-warning">✕ Incorrect character</div>}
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

            <div className="race-hud">
                <StatCard label="WPM" value={wpm} />
                <StatCard label="Accuracy" value={`${accuracy}%`} />
                <StatCard label="Mistakes" value={mistakes} />
                <StatCard label="Time" value={`${elapsedTime.toFixed(1)}s`} />
            </div>

            {isMultiplayer && (
                <>
                    {multiplayerError && <p className="auth-error">{multiplayerError}</p>}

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

            {!isMultiplayer && !importedSnippet && (
                <div className="lobby-actions">
                    <button type="button" className="secondary-btn" onClick={onExit}>
                        Back to Lobby
                    </button>
                </div>
            )}
        </div>
    );
}

export default TypingChallenge;
