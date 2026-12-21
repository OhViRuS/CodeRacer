import { useEffect, useRef, useState } from 'react';
import { sendChatMessage as sendChatMessageApi } from '../api/raceHubApi';
import getHubErrorMessage from '../utils/getHubErrorMessage';

export const CHAT_MAX_LENGTH = 200;
export const CHAT_MAX_VISIBLE_MESSAGES = 100;

export default function useLobbyChat(connection, lobbyId) {
    const [messageState, setMessageState] = useState({
        lobbyId: null,
        messages: []
    });

    const messages = messageState.lobbyId === lobbyId ? messageState.messages : [];
    const [error, setError] = useState(null);
    const [isSending, setIsSending] = useState(false);

    const sendingRef = useRef(false);

    useEffect(() => {
        if (!connection || !lobbyId) {
            return undefined;
        }

        function handleMessage(message) {
            if (!message || message.lobbyId !== lobbyId) {
                return;
            }

            setMessageState(current => {
                const currentMessages = current.lobbyId === lobbyId ? current.messages : [];

                if (currentMessages.some(existing => existing.id === message.id)) {
                    return current;
                }

                const receivedMessage = {
                    ...message,
                    isOwn: message.connectionId === connection.connectionId
                };

                return {
                    lobbyId,
                    messages: [...currentMessages, receivedMessage].slice(
                        -CHAT_MAX_VISIBLE_MESSAGES
                    )
                };
            });
        }

        connection.on('ChatMessageReceived', handleMessage);

        return () => {
            connection.off('ChatMessageReceived', handleMessage);
        };
    }, [connection, lobbyId]);

    async function sendMessage(text) {
        if (sendingRef.current) {
            return false;
        }

        const trimmed = text.trim();

        if (!trimmed) {
            setError('The message cannot be empty.');
            return false;
        }

        if (trimmed.length > CHAT_MAX_LENGTH) {
            setError(`The message must be at most ${CHAT_MAX_LENGTH} characters.`);
            return false;
        }

        if (!connection || !lobbyId) {
            setError('Not connected to the race server.');
            return false;
        }

        sendingRef.current = true;
        setIsSending(true);
        setError(null);

        try {
            await sendChatMessageApi(connection, trimmed);
            return true;
        } catch (sendError) {
            setError(getHubErrorMessage(sendError, 'Failed to send message.'));
            return false;
        } finally {
            sendingRef.current = false;
            setIsSending(false);
        }
    }

    function clearError() {
        setError(null);
    }

    return {
        messages,
        error,
        isSending,
        sendMessage,
        clearError
    };
}
