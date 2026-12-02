import { useEffect, useState } from 'react';
import {
    createLobby as createLobbyRequest,
    joinLobby as joinLobbyRequest,
    closeLobby as closeLobbyRequest,
    leaveLobby as leaveLobbyRequest,
    startGame as startGameRequest
} from '../api/raceHubApi';


function useLobby(connection) {
    const [state, setState] = useState({
        connection: null,
        lobby: null,
        error: null
    });

    function clearError() {
        setState(current => ({
            ...current,
            error: null
        }));
    }

    const isCurrentConnection = state.connection === connection;
    const lobby = isCurrentConnection ? state.lobby : null;
    const error = isCurrentConnection ? state.error : null;

    useEffect(() => {
        if (!connection) {
            return;
        }

        function handleLobbyUpdated(updatedLobby) {
            setState(current => {
                if (
                    current.connection !== connection ||
                    current.lobby?.id !== updatedLobby.id
                ) {
                    return current;
                }

                return {
                    ...current,
                    lobby: updatedLobby
                };
            });
        }

        function handlePlayerLeft(playerLeft) {
            setState(current => {
                if (
                    current.connection !== connection ||
                    current.lobby?.id !== playerLeft.lobby.id
                ) {
                    return current;
                }

                return {
                    ...current,
                    lobby: playerLeft.lobby
                };
            });
        }

        function handleLobbyClosed(lobbyId) {
            setState(current => {
                if (
                    current.connection !== connection ||
                    current.lobby?.id !== lobbyId
                ) {
                    return current;
                }

                return {
                    connection,
                    lobby: null,
                    error: null
                };
            });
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

    async function createLobby(userName) {
        if (!connection) {
            setState({
                connection,
                lobby: null,
                error: 'Not connected to the race server.'
            });

            return false;
        }

        try {
            const room = await createLobbyRequest(connection, userName);

            setState({
                connection,
                lobby: room,
                error: null
            });

            return true;
        } catch (error) {
            setState({
                connection,
                lobby: null,
                error: error.message || 'Failed to create lobby.'
            });

            return false;
        }
    }

    async function joinLobby(lobbyId, userName) {
        if (!connection) {
            setState({
                connection,
                lobby: null,
                error: 'Not connected to the race server.'
            });

            return false;
        }

        try {
            const room = await joinLobbyRequest(
                connection,
                lobbyId,
                userName
            );

            setState({
                connection,
                lobby: room,
                error: null
            });

            return true;
        } catch (error) {
            setState({
                connection,
                lobby: null,
                error: error.message || 'Failed to join lobby.'
            });

            return false;
        }
    }

    async function closeLobby() {
        if (!connection || !lobby) {
            return;
        }

        try {
            await closeLobbyRequest(connection, lobby.id);

            setState({
                connection,
                lobby: null,
                error: null
            });
        } catch (error) {
            setState({
                connection,
                lobby,
                error: error.message || 'Failed to close lobby.'
            });
        }
    }

    async function leaveLobby() {
        if (!connection || !lobby) {
            return;
        }

        try {
            await leaveLobbyRequest(connection);

            setState({
                connection,
                lobby: null,
                error: null
            });
        } catch (error) {
            setState({
                connection,
                lobby,
                error: error.message || 'Failed to leave lobby.'
            });
        }
    }

    async function startGame(language, difficulty, topic) {
        if (!connection || !lobby) {
            return false;
        }

        try {
            await startGameRequest(
                connection,
                lobby.id,
                language,
                difficulty,
                topic
            );

            setState(current => {
                if (current.connection !== connection) {
                    return current;
                }

                return {
                    ...current,
                    error: null
                };
            });

            return true;
        } catch (error) {
            setState(current => {
                if (current.connection !== connection) {
                    return current;
                }

                return {
                    ...current,
                    error: error.message || 'Failed to start game.'
                };
            });

            return false;
        }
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
