import { useEffect, useState } from 'react';
import { createRaceHubConnection } from '../api/raceHubApi';

const RETRY_DELAYS = [
    1000,
    2000,
    5000,
    10000,
    30000
];

export function useRaceHub(token) {
    const [hubState, setHubState] = useState({
        token: null,
        connection: null,
        error: null,
    });

    useEffect(() => {
        let cancelled = false;
        let activeConnection = null;
        let retryTimeout = null;
        let retryAttempt = 0;

        function clearRetryTimeout() {
            if (retryTimeout !== null) {
                clearTimeout(retryTimeout);
                retryTimeout = null;
            }
        }

        function scheduleReconnect(error) {
            if (cancelled) {
                return;
            }

            clearRetryTimeout();

            const delay =
                RETRY_DELAYS[
                Math.min(
                    retryAttempt,
                    RETRY_DELAYS.length - 1
                )
                ];

            retryAttempt += 1;

            setHubState({
                token,
                connection: null,
                error: error ?? null,
            });

            retryTimeout = setTimeout(() => {
                void connect();
            }, delay);
        }

        async function connect() {
            if (cancelled) {
                return;
            }

            clearRetryTimeout();

            const hubConnection =
                createRaceHubConnection(token);

            activeConnection = hubConnection;

            hubConnection.onclose(error => {
                if (
                    cancelled ||
                    activeConnection !== hubConnection
                ) {
                    return;
                }

                activeConnection = null;
                scheduleReconnect(error);
            });

            try {
                await hubConnection.start();

                if (
                    cancelled ||
                    activeConnection !== hubConnection
                ) {
                    await hubConnection.stop();
                    return;
                }

                retryAttempt = 0;

                setHubState({
                    token,
                    connection: hubConnection,
                    error: null,
                });
            } catch (error) {
                if (activeConnection === hubConnection) {
                    activeConnection = null;
                }

                if (!cancelled) {
                    scheduleReconnect(error);
                }
            }
        }

        async function reconnectImmediately() {
            clearRetryTimeout();

            const previousConnection = activeConnection;
            activeConnection = null;

            if (previousConnection) {
                await previousConnection.stop();
            }

            if (cancelled) {
                return;
            }

            retryAttempt = 0;
            void connect();
        }

        function handlePageShow(event) {
            if (event.persisted) {
                void reconnectImmediately();
            }
        }

        window.addEventListener(
            'pageshow',
            handlePageShow
        );

        void connect();

        return () => {
            cancelled = true;
            clearRetryTimeout();

            window.removeEventListener(
                'pageshow',
                handlePageShow
            );

            if (activeConnection) {
                void activeConnection.stop();
            }
        };
    }, [token]);

    const isCurrentConnection =
        hubState.token === token;

    return {
        connection:
            isCurrentConnection
                ? hubState.connection
                : null,

        isConnected:
            isCurrentConnection &&
            hubState.connection !== null,

        connectionError:
            isCurrentConnection
                ? hubState.error
                : null,
    };
}
