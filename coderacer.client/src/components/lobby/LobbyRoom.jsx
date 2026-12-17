import { useState } from 'react';
import CodeSnippetDisplay from '../CodeSnippetDisplay';
import CloseLobbyModal from '../CloseLobbyModal';
import useLanguage from '../../hooks/useLanguage';

function InviteRow({ lobbyId, isLinkCopied, onCopy }) {
    return (
        <div className="lobby-invite-row">
            <p className="lobby-id-text">
                <strong>ID:</strong> <code>{lobbyId}</code>
            </p>

            <button
                type="button"
                className={
                    isLinkCopied
                        ? 'secondary-btn lobby-copy-btn copied'
                        : 'secondary-btn lobby-copy-btn'
                }
                onClick={() => void onCopy(lobbyId)}
            >
                {isLinkCopied ? 'Copied Link!' : 'Copy Invite Link'}
            </button>
        </div>
    );
}

// The screen while the player is in a lobby: its code, host and players. The host also picks
// the snippet (with the filters) and can start the race or close the lobby; others can leave.
function LobbyRoom({ lobby, isHost, error, invite, onStartGame, onCloseLobby, onLeaveLobby }) {
    const { selectedLanguage, selectLanguage } = useLanguage();
    const [selectedDifficulty, setSelectedDifficulty] = useState(null);
    const [selectedTopic, setSelectedTopic] = useState(null);
    const [previewSnippetId, setPreviewSnippetId] = useState(null);
    const [isCloseModalOpen, setIsCloseModalOpen] = useState(false);

    return (
        <div key="lobby" className="lobby-card">
            <h2>Lobby</h2>

            <InviteRow
                lobbyId={lobby.id}
                isLinkCopied={invite.isLinkCopied}
                onCopy={invite.copyInviteLink}
            />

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
                        <button className="secondary-btn" onClick={() => setIsCloseModalOpen(true)}>
                            Close Lobby
                        </button>

                        <button
                            className="primary-btn"
                            onClick={() => onStartGame(previewSnippetId)}
                            disabled={!previewSnippetId}
                        >
                            Start Game
                        </button>
                    </>
                ) : (
                    <button className="secondary-btn" onClick={onLeaveLobby}>
                        Leave Lobby
                    </button>
                )}
            </div>

            {isHost && (
                <CloseLobbyModal
                    isOpen={isCloseModalOpen}
                    onClose={() => setIsCloseModalOpen(false)}
                    onConfirm={onCloseLobby}
                />
            )}
        </div>
    );
}

export default LobbyRoom;
