import { useEffect, useState } from 'react';
import { createRaceHubConnection } from '../api/raceHubApi';

export function useRaceHub(token) {
    const [hubState, setHubState] = useState({
        token: null,
        connection: null,
        error: null,
    });

    useEffect(() => {
        const hubConnection = createRaceHubConnection(token);
        let cancelled = false;

        hubConnection.onclose(() => {
            if (!cancelled) {
                setHubState({
                    token,
                    connection: null,
                    error: null,
                });
            }
        });

        async function connect() {
            try {
                await hubConnection.start();

                if (cancelled) {
                    await hubConnection.stop();
                    return;
                }

                setHubState({
                    token,
                    connection: hubConnection,
                    error: null,
                });
            } catch (error) {
                if (!cancelled) {
                    setHubState({
                        token,
                        connection: null,
                        error,
                    });
                }
            }
        }

        void connect();

        return () => {
            cancelled = true;
            void hubConnection.stop();
        };
    }, [token]);

    const isCurrentConnection = hubState.token === token;

    return {
        connection: isCurrentConnection ? hubState.connection : null,
        isConnected:
            isCurrentConnection && hubState.connection !== null,
        connectionError:
            isCurrentConnection ? hubState.error : null,
    };
}
