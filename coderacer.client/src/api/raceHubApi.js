import { HubConnectionBuilder } from '@microsoft/signalr';

const RACE_HUB_URL = '/hubs/race';

const LANGUAGE_VALUES = {
    CSharp: 0,
    Cpp: 1,
    Python: 2,
    JavaScript: 3
};

const DIFFICULTY_VALUES = {
    Easy: 0,
    Medium: 1,
    Hard: 2
};

export function createRaceHubConnection(token) {
    const builder = new HubConnectionBuilder();

    if (token) {
        return builder
            .withUrl(RACE_HUB_URL, {
                accessTokenFactory: () => token,
            })
            .build();
    }

    return builder
        .withUrl(RACE_HUB_URL)
        .build();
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

export async function startGame(
    connection,
    lobbyId,
    language,
    difficulty,
    topic
) {
    const languageValue =
        language == null ? null : LANGUAGE_VALUES[language];

    const difficultyValue =
        difficulty == null ? null : DIFFICULTY_VALUES[difficulty];

    return connection.invoke(
        'StartGame',
        lobbyId,
        languageValue,
        difficultyValue,
        topic
    );
}

export async function updateProgress(connection, typedText) {
    return connection.invoke('UpdateProgress', typedText);
}
