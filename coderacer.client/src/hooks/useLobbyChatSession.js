import useLobbyChat from './useLobbyChat';
import useLobbyChatUi from './useLobbyChatUi';

export default function useLobbyChatSession({ connection, lobbyId, isVisible }) {
    const chat = useLobbyChat(connection, lobbyId);

    const ui = useLobbyChatUi({
        messages: chat.messages,
        isVisible
    });

    return {
        chat,
        ui
    };
}
