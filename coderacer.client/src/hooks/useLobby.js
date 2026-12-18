import { useEffect, useState } from 'react';
import {
    createLobby as createLobbyRequest,
    joinLobby as joinLobbyRequest,
    closeLobby as closeLobbyRequest,
    leaveLobby as leaveLobbyRequest,
    startGame as startGameRequest
} from '../api/raceHubApi';

const NOT_CONNECTED_MESSAGE = 'Not connected to the race server.';

// Marks an outcome that leaves the lobby as it is now and only updates the error. Used when a
// request fails, so a lobby that a server event changed or closed meanwhile is not overwritten
// with the state from before the request.
const KEEP_LOBBY = Symbol('keep lobby');

function getHubErrorMessage(error, fallback) {
    const message = error?.message;

    if (!message) {
        return fallback;
    }

    const hubExceptionPrefix = 'HubException: ';
    const prefixIndex = message.indexOf(hubExceptionPrefix);

    if (prefixIndex >= 0) {
        return message.slice(prefixIndex + hubExceptionPrefix.length);
    }

    return message;
}

// The lobby the player is in, kept in step with the race hub's lobby events, plus the actions
// that change it. Every action runs through runHubAction, so they all handle success, failure
// and error messages the same way.
function useLobby(connection) {
    const [state, setState] = useState({
        connection: null,
        lobby: null,
        error: null
    });

    const isCurrentConnection = state.connection === connection;
    const lobby = isCurrentConnection ? state.lobby : null;
    const error = isCurrentConnection ? state.error : null;

    function clearError() {
        setState(current => ({
            ...current,
            error: null
        }));
    }

    useEffect(() => {
        if (!connection) {
            return;
        }

        // Applies a server event only when it is about the lobby this connection is in.
        function updateIfCurrentLobby(lobbyId, nextState) {
            setState(current => {
                if (current.connection !== connection || current.lobby?.id !== lobbyId) {
                    return current;
                }

                return nextState(current);
            });
        }

        function handleLobbyUpdated(updatedLobby) {
            updateIfCurrentLobby(updatedLobby.id, current => ({ ...current, lobby: updatedLobby }));
        }

        function handlePlayerLeft(playerLeft) {
            updateIfCurrentLobby(playerLeft.lobby.id, current => ({
                ...current,
                lobby: playerLeft.lobby
            }));
        }

        function handleLobbyClosed(lobbyId) {
            updateIfCurrentLobby(lobbyId, () => ({ connection, lobby: null, error: null }));
        }

        connection.on('LobbyUpdated', handleLobbyUpdated);
        connection.on('PlayerLeft', handlePlayerLeft);
        connection.on('LobbyClosed', handleLobbyClosed);

        return () => {
            connection.off('LobbyUpdated', handleLobbyUpdated);
            connection.off('PlayerLeft', handlePlayerLeft);
            connection.off('LobbyClosed', handleLobbyClosed);
        };
    }, [connection]);

    function applyOutcome(nextLobby, nextError) {
        if (nextLobby === KEEP_LOBBY) {
            setState(current =>
                current.connection !== connection ? current : { ...current, error: nextError }
            );
            return;
        }

        setState({ connection, lobby: nextLobby, error: nextError });
    }

    // Runs one hub request. On success the lobby becomes lobbyAfterSuccess(result); on failure
    // it becomes lobbyAfterFailure and the server's message (or the fallback) is shown.
    // Returns whether the request succeeded.
    async function runHubAction(
        request,
        fallbackMessage,
        { lobbyAfterSuccess, lobbyAfterFailure }
    ) {
        try {
            const result = await request();
            applyOutcome(lobbyAfterSuccess(result), null);
            return true;
        } catch (requestError) {
            applyOutcome(lobbyAfterFailure, getHubErrorMessage(requestError, fallbackMessage));
            return false;
        }
    }

    // Creating or joining needs a connection; the others only make sense inside a lobby.
    async function enterLobby(request, fallbackMessage) {
        if (!connection) {
            applyOutcome(null, NOT_CONNECTED_MESSAGE);
            return false;
        }

        return runHubAction(request, fallbackMessage, {
            lobbyAfterSuccess: room => room,
            lobbyAfterFailure: null
        });
    }

    function createLobby(userName) {
        return enterLobby(
            () => createLobbyRequest(connection, userName),
            'Failed to create lobby.'
        );
    }

    function joinLobby(lobbyId, userName) {
        return enterLobby(
            () => joinLobbyRequest(connection, lobbyId, userName),
            'Failed to join lobby.'
        );
    }

    async function closeLobby() {
        if (!connection || !lobby) {
            return;
        }

        await runHubAction(
            () => closeLobbyRequest(connection, lobby.id),
            'Failed to close lobby.',
            {
                lobbyAfterSuccess: () => null,
                lobbyAfterFailure: KEEP_LOBBY
            }
        );
    }

    async function leaveLobby() {
        if (!connection || !lobby) {
            return false;
        }

        return runHubAction(() => leaveLobbyRequest(connection), 'Failed to leave lobby.', {
            lobbyAfterSuccess: () => null,
            lobbyAfterFailure: KEEP_LOBBY
        });
    }

    async function startGame(snippetId) {
        if (!connection || !lobby) {
            return false;
        }

        // The game itself arrives as a GameStarted event; here only the error is updated.
        return runHubAction(
            () => startGameRequest(connection, lobby.id, snippetId),
            'Failed to start game.',
            {
                lobbyAfterSuccess: () => KEEP_LOBBY,
                lobbyAfterFailure: KEEP_LOBBY
            }
        );
    }

    return {
        lobby,
        error,
        createLobby,
        joinLobby,
        closeLobby,
        leaveLobby,
        startGame,
        clearError
    };
}

export default useLobby;
