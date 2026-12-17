import { vi } from 'vitest';
import { HubConnectionState } from '@microsoft/signalr';
import { jsonResponse } from './http';
import { createFakeHubConnection } from './fakeHubConnection';

// A tiny stand-in for the CodeRacer API. Each route is "METHOD /path" (no query string)
// mapped to a response from test/http.js, or to a function that receives the request and
// returns one. Unknown routes answer 404 so a missing route
// shows up as a failing test instead of hanging. Every request is recorded.
export function createFakeServer(routes = {}) {
    const requests = [];
    const handlers = { ...routes };

    const fetchMock = vi.fn(async (url, options = {}) => {
        const parsed = new URL(url, 'http://localhost');
        const method = options.method ?? 'GET';
        const request = {
            method,
            path: parsed.pathname,
            query: Object.fromEntries(parsed.searchParams),
            headers: options.headers ?? {},
            body: typeof options.body === 'string' ? JSON.parse(options.body) : options.body
        };
        requests.push(request);

        const handler = handlers[`${method} ${parsed.pathname}`];
        if (!handler) {
            return jsonResponse({ message: `No fake route for ${method} ${url}` }, { status: 404 });
        }

        return typeof handler === 'function' ? handler(request) : handler;
    });

    return {
        fetch: fetchMock,
        requests,
        route(key, handler) {
            handlers[key] = handler;
        },
        requestsTo(method, path) {
            return requests.filter(request => request.method === method && request.path === path);
        }
    };
}

// A fake race hub that useRaceHub can start and stop, with the event helpers from
// createFakeHubConnection so tests can play the server's part.
export function createFakeRaceHub(connectionId = 'me') {
    const connection = createFakeHubConnection();

    Object.assign(connection, {
        connectionId,
        state: HubConnectionState.Disconnected,
        start: vi.fn(async () => {
            connection.state = HubConnectionState.Connected;
        }),
        stop: vi.fn(async () => {
            connection.state = HubConnectionState.Disconnected;
        }),
        onclose: vi.fn()
    });

    return connection;
}
