import useLobbyChat from './useLobbyChat';
import useLobbyChatUi from './useLobbyChatUi';

export default function useLobbyChatSession({ connection, lobbyId }) {
    const chat = useLobbyChat(connection, lobbyId);

    const ui = useLobbyChatUi({
        messages: chat.messages,
        lobbyId
    });

    return {
        chat,
        ui
    };
}
