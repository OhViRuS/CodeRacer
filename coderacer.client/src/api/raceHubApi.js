import { HubConnectionBuilder } from '@microsoft/signalr';

const RACE_HUB_URL = '/hubs/race';

export function createRaceHubConnection(token) {
    const builder = new HubConnectionBuilder();

    if (token) {
        return builder
            .withUrl(RACE_HUB_URL, {
                accessTokenFactory: () => token
            })
            .build();
    }

    return builder.withUrl(RACE_HUB_URL).build();
}

export async function createLobby(connection, userName) {
    return connection.invoke('CreateLobby', userName);
}

export async function joinLobby(connection, lobbyId, userName) {
    return connection.invoke('JoinLobby', lobbyId, userName);
}

export async function closeLobby(connection, lobbyId) {
    return connection.invoke('CloseLobby', lobbyId);
}

export async function leaveLobby(connection) {
    return connection.invoke('LeaveLobby');
}

export async function startGame(connection, lobbyId, snippetId) {
    return connection.invoke('StartGame', lobbyId, snippetId);
}

export async function updateProgress(connection, typedText) {
    return connection.invoke('UpdateProgress', typedText);
}

export function sendChatMessage(connection, text) {
    return connection.invoke('SendChatMessage', text);
}
