import { useState } from 'react';
import useLobbyChat, { CHAT_MAX_LENGTH } from '../hooks/useLobbyChat';
import useLobbyChatUi from '../hooks/useLobbyChatUi';
import '../styles/LobbyChat.css';

function formatTime(value) {
    const date = new Date(value);

    if (Number.isNaN(date.getTime())) {
        return '';
    }

    return date.toLocaleTimeString([], {
        hour: '2-digit',
        minute: '2-digit'
    });
}

function LobbyChat({ connection, lobbyId, isConnected, currentUserName }) {
    const { messages, error, isSending, sendMessage, clearError } = useLobbyChat(
        connection,
        lobbyId
    );

    const {
        isOpen,
        unreadCount,
        messagesRef,
        inputRef,
        toggleRef,
        isOwnMessage,
        handleOpen,
        handleClose,
        handleMessagesScroll
    } = useLobbyChatUi({
        messages,
        connection,
        currentUserName
    });

    const [draft, setDraft] = useState('');
    const [censorEnabled, setCensorEnabled] = useState(true);

    async function handleSubmit(event) {
        event.preventDefault();

        if (!isConnected || isSending || !draft.trim()) {
            return;
        }

        const sent = await sendMessage(draft);

        if (sent) {
            setDraft('');
        }
    }

    if (!isOpen) {
        return (
            <button
                ref={toggleRef}
                type="button"
                className="lobby-chat-toggle"
                aria-expanded="false"
                aria-controls="lobby-chat-panel"
                onClick={handleOpen}
            >
                Chat
                {unreadCount > 0 && (
                    <span
                        className="lobby-chat-unread"
                        aria-label={`${unreadCount} unread ${
                            unreadCount === 1 ? 'message' : 'messages'
                        }`}
                    >
                        {unreadCount}
                    </span>
                )}
            </button>
        );
    }

    return (
        <section id="lobby-chat-panel" className="lobby-chat" aria-label="Lobby chat">
            <div className="lobby-chat-header">
                <div>
                    <h3>Lobby Chat</h3>
                    <span className={isConnected ? 'chat-status connected' : 'chat-status'}>
                        {isConnected ? 'Connected' : 'Reconnecting...'}
                    </span>
                </div>

                <label className="chat-censor-toggle">
                    <input
                        type="checkbox"
                        checked={censorEnabled}
                        onChange={event => setCensorEnabled(event.target.checked)}
                    />
                    Censor language
                </label>
            </div>

            <button
                type="button"
                className="lobby-chat-close"
                aria-label="Close chat"
                onClick={handleClose}
            >
                ×
            </button>

            <div
                ref={messagesRef}
                className="lobby-chat-messages"
                role="log"
                aria-live="polite"
                aria-relevant="additions"
                onScroll={handleMessagesScroll}
            >
                {messages.length === 0 ? (
                    <p className="lobby-chat-empty">No messages yet. Say hello!</p>
                ) : (
                    messages.map(message => {
                        const ownMessage = isOwnMessage(message);
                        const displayedText = censorEnabled
                            ? (message.censoredText ?? message.text)
                            : message.text;

                        return (
                            <div
                                key={message.id}
                                className={
                                    ownMessage
                                        ? 'lobby-chat-message lobby-chat-message-own'
                                        : 'lobby-chat-message'
                                }
                            >
                                <div className="lobby-chat-message-meta">
                                    <strong>{message.userName}</strong>

                                    {ownMessage && (
                                        <span className="lobby-chat-you-label">You</span>
                                    )}

                                    <time dateTime={message.sentAt}>
                                        {formatTime(message.sentAt)}
                                    </time>
                                </div>

                                <p>{displayedText}</p>
                            </div>
                        );
                    })
                )}
            </div>

            {error && (
                <p className="lobby-chat-error" role="alert">
                    {error}
                </p>
            )}

            <form className="lobby-chat-form" onSubmit={handleSubmit}>
                <div className="lobby-chat-input-wrap">
                    <input
                        ref={inputRef}
                        type="text"
                        value={draft}
                        maxLength={CHAT_MAX_LENGTH}
                        placeholder={
                            isConnected ? 'Type a message...' : 'Waiting for connection...'
                        }
                        aria-label="Chat message"
                        disabled={!isConnected}
                        onChange={event => {
                            setDraft(event.target.value);

                            if (error) {
                                clearError();
                            }
                        }}
                    />

                    <span className="lobby-chat-counter">
                        {draft.length}/{CHAT_MAX_LENGTH}
                    </span>
                </div>

                <button
                    type="submit"
                    className="primary-btn lobby-chat-send"
                    disabled={!isConnected || isSending || !draft.trim()}
                >
                    {isSending ? 'Sending...' : 'Send'}
                </button>
            </form>
        </section>
    );
}

export default LobbyChat;
