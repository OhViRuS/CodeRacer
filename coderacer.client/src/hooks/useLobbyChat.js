import { useEffect, useRef, useState } from 'react';
import { sendChatMessage as sendChatMessageApi } from '../api/raceHubApi';

export const CHAT_MAX_LENGTH = 200;
export const CHAT_MAX_VISIBLE_MESSAGES = 100;

function getHubErrorMessage(error, fallback) {
    const message = error instanceof Error ? error.message : '';

    if (!message) {
        return fallback;
    }

    const marker = 'HubException:';
    const markerIndex = message.lastIndexOf(marker);

    if (markerIndex >= 0) {
        const serverMessage = message.slice(markerIndex + marker.length).trim();

        return serverMessage || fallback;
    }

    return message;
}

export default function useLobbyChat(connection, lobbyId) {
    const [messages, setMessages] = useState([]);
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

            setMessages(current => {
                if (current.some(existing => existing.id === message.id)) {
                    return current;
                }

                return [...current, message].slice(-CHAT_MAX_VISIBLE_MESSAGES);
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
