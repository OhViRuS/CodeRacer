import { beforeEach, describe, expect, it, vi } from 'vitest';

const builder = vi.hoisted(() => {
    const instance = {
        withUrl: vi.fn(),
        build: vi.fn()
    };
    instance.withUrl.mockReturnValue(instance);
    return instance;
});

vi.mock('@microsoft/signalr', () => ({
    HubConnectionBuilder: vi.fn(function HubConnectionBuilder() {
        return builder;
    })
}));

import {
    closeLobby,
    createLobby,
    createRaceHubConnection,
    joinLobby,
    leaveLobby,
    sendChatMessage,
    startGame,
    updateProgress
} from './raceHubApi';

describe('createRaceHubConnection', () => {
    beforeEach(() => {
        builder.withUrl.mockClear();
        builder.build.mockReset();
    });

    it('connects to the race hub with the token for a signed-in player', () => {
        const connection = {};
        builder.build.mockReturnValue(connection);

        expect(createRaceHubConnection('jwt')).toBe(connection);

        const [url, options] = builder.withUrl.mock.calls[0];
        expect(url).toBe('/hubs/race');
        expect(options.accessTokenFactory()).toBe('jwt');
    });

    it('connects without a token for a guest', () => {
        createRaceHubConnection(null);

        expect(builder.withUrl).toHaveBeenCalledWith('/hubs/race');
    });
});

describe('hub methods', () => {
    const connection = { invoke: vi.fn() };

    beforeEach(() => {
        connection.invoke.mockReset();
        connection.invoke.mockResolvedValue('result');
    });

    it.each([
        ['createLobby', () => createLobby(connection, 'ana'), ['CreateLobby', 'ana']],
        ['joinLobby', () => joinLobby(connection, 'ABC123', 'ana'), ['JoinLobby', 'ABC123', 'ana']],
        ['closeLobby', () => closeLobby(connection, 'ABC123'), ['CloseLobby', 'ABC123']],
        ['leaveLobby', () => leaveLobby(connection), ['LeaveLobby']],
        [
            'startGame',
            () => startGame(connection, 'ABC123', 'snippet-1'),
            ['StartGame', 'ABC123', 'snippet-1']
        ],
        ['updateProgress', () => updateProgress(connection, 'int x'), ['UpdateProgress', 'int x']],
        [
            'sendChatMessage',
            () => sendChatMessage(connection, 'Hello lobby'),
            ['SendChatMessage', 'Hello lobby']
        ]
    ])('%s invokes the matching hub method', async (_name, call, expectedArgs) => {
        await expect(call()).resolves.toBe('result');
        expect(connection.invoke).toHaveBeenCalledWith(...expectedArgs);
    });
});
