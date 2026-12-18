import { useCallback, useEffect, useRef, useState } from 'react';
import { HubConnectionState } from '@microsoft/signalr';
import { createRaceHubConnection } from '../api/raceHubApi';

const RETRY_DELAYS = [1000, 2000, 5000, 10000, 30000];

export function useRaceHub(token) {
    const [hubState, setHubState] = useState({
        token: null,
        connection: null,
        error: null
    });
    const reconnectNowRef = useRef(() => {});

    useEffect(() => {
        let cancelled = false;
        let activeConnection = null;
        let initialConnectTimeout = null;
        let retryTimeout = null;
        let retryAttempt = 0;

        function clearInitialConnectTimeout() {
            if (initialConnectTimeout !== null) {
                clearTimeout(initialConnectTimeout);
                initialConnectTimeout = null;
            }
        }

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

            const delay = RETRY_DELAYS[Math.min(retryAttempt, RETRY_DELAYS.length - 1)];

            retryAttempt += 1;

            setHubState({
                token,
                connection: null,
                error: error ?? null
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

            const hubConnection = createRaceHubConnection(token);

            activeConnection = hubConnection;

            hubConnection.onclose(error => {
                if (cancelled || activeConnection !== hubConnection) {
                    return;
                }

                activeConnection = null;
                scheduleReconnect(error);
            });

            try {
                await hubConnection.start();

                if (cancelled || activeConnection !== hubConnection) {
                    await hubConnection.stop();
                    return;
                }

                retryAttempt = 0;

                setHubState({
                    token,
                    connection: hubConnection,
                    error: null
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

        function handlePageShow(event) {
            if (!event.persisted || cancelled) {
                return;
            }

            if (activeConnection && activeConnection.state !== HubConnectionState.Disconnected) {
                return;
            }

            activeConnection = null;
            clearRetryTimeout();
            retryAttempt = 0;

            void connect();
        }

        function handlePageHide() {
            clearInitialConnectTimeout();
            clearRetryTimeout();

            if (activeConnection && activeConnection.state !== HubConnectionState.Disconnected) {
                const connectionToStop = activeConnection;
                activeConnection = null;
                setHubState({
                    token,
                    connection: null,
                    error: null
                });
                void connectionToStop.stop();
            }
        }

        reconnectNowRef.current = () => {
            if (cancelled || retryTimeout === null || activeConnection !== null) {
                return;
            }

            clearRetryTimeout();
            retryAttempt = 0;
            void connect();
        };

        window.addEventListener('pageshow', handlePageShow);
        window.addEventListener('pagehide', handlePageHide);

        // Defer initial start by one macrotask so React StrictMode's immediate dev
        // unmount/remount does not abort the first SignalR negotiation mid-flight.
        initialConnectTimeout = setTimeout(() => {
            initialConnectTimeout = null;
            void connect();
        }, 0);

        return () => {
            cancelled = true;
            reconnectNowRef.current = () => {};
            clearInitialConnectTimeout();
            clearRetryTimeout();

            window.removeEventListener('pageshow', handlePageShow);
            window.removeEventListener('pagehide', handlePageHide);

            if (activeConnection) {
                void activeConnection.stop();
            }
        };
    }, [token]);

    const reconnectNow = useCallback(() => {
        reconnectNowRef.current();
    }, []);

    const isCurrentConnection = hubState.token === token;

    return {
        connection: isCurrentConnection ? hubState.connection : null,

        isConnected: isCurrentConnection && hubState.connection !== null,

        connectionError: isCurrentConnection ? hubState.error : null,

        reconnectNow
    };
}
