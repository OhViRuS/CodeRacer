import { vi } from 'vitest';

// A stand-in for a SignalR HubConnection: records on/off handlers so a test can
// emit server events, and lets each test decide what invoke() returns.
export function createFakeHubConnection() {
    const handlers = new Map();

    const connection = {
        on: vi.fn((eventName, handler) => {
            if (!handlers.has(eventName)) {
                handlers.set(eventName, new Set());
            }
            handlers.get(eventName).add(handler);
        }),
        off: vi.fn((eventName, handler) => {
            handlers.get(eventName)?.delete(handler);
        }),
        invoke: vi.fn(),
        emit(eventName, ...args) {
            for (const handler of handlers.get(eventName) ?? []) {
                handler(...args);
            }
        },
        handlerCount(eventName) {
            return handlers.get(eventName)?.size ?? 0;
        }
    };

    return connection;
}
