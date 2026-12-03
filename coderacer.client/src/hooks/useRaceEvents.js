import { useEffect, useState } from 'react';

function useRaceEvents(connection) {
    const [state, setState] = useState({
        connection: null,
        gameStarted: null,
        gameFinished: null,
        playerProgress: {},
        raceVersion: 0
    });

    useEffect(() => {
        if (!connection) {
            return;
        }

        function handleGameStarted(gameStarted) {
            const playerProgress = {};

            for (const player of gameStarted.lobby.players) {
                playerProgress[player.connectionId] = {
                    connectionId: player.connectionId,
                    progressPercentage: player.progressPercentage,
                    wpm: player.wpm,
                    isFinished: player.isFinished
                };
            }

            setState(current => ({
                connection,
                gameStarted,
                gameFinished: null,
                playerProgress,
                raceVersion:
                    current.connection === connection
                        ? current.raceVersion + 1
                        : 1
            }));
        }

        function handlePlayerProgressUpdated(progress) {
            setState(current => {
                if (
                    current.connection !== connection ||
                    !current.gameStarted
                ) {
                    return current;
                }

                return {
                    ...current,
                    playerProgress: {
                        ...current.playerProgress,
                        [progress.connectionId]: progress
                    }
                };
            });
        }

        function handleGameFinished(finishedLobby) {
            setState(current => {
                if (
                    current.connection !== connection ||
                    current.gameStarted?.lobby.id !== finishedLobby.id
                ) {
                    return current;
                }

                return {
                    ...current,
                    gameFinished: finishedLobby
                };
            });
        }

        function handleLobbyClosed(lobbyId) {
            setState(current => {
                if (
                    current.connection !== connection ||
                    current.gameStarted?.lobby.id !== lobbyId
                ) {
                    return current;
                }

                return {
                    ...current,
                    gameStarted: null,
                    gameFinished: null,
                    playerProgress: {}
                };
            });
        }

        connection.on('GameStarted', handleGameStarted);

        connection.on(
            'PlayerProgressUpdated',
            handlePlayerProgressUpdated
        );

        connection.on('GameFinished', handleGameFinished);
        connection.on('LobbyClosed', handleLobbyClosed);

        return () => {
            connection.off('GameStarted', handleGameStarted);

            connection.off(
                'PlayerProgressUpdated',
                handlePlayerProgressUpdated
            );

            connection.off('GameFinished', handleGameFinished);
            connection.off('LobbyClosed', handleLobbyClosed);
        };
    }, [connection]);

    const isCurrentConnection = state.connection === connection;

    function clearGameStarted() {
        setState(current => {
            if (current.connection !== connection) {
                return current;
            }

            return {
                ...current,
                gameStarted: null,
                gameFinished: null,
                playerProgress: {}
            };
        });
    }

    return {
        gameStarted: isCurrentConnection
            ? state.gameStarted
            : null,
        gameFinished: isCurrentConnection
            ? state.gameFinished
            : null,
        playerProgress: isCurrentConnection
            ? state.playerProgress
            : {},
        raceVersion: isCurrentConnection
            ? state.raceVersion
            : 0,
        clearGameStarted
    };
}

export default useRaceEvents;
