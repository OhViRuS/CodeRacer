import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import App from './App';
import { createRaceHubConnection } from './api/raceHubApi';
import { STORAGE_KEYS } from './utils/storage';
import { jsonResponse } from './test/http';
import { createFakeRaceHub, createFakeServer } from './test/fakeServer';

// Integration tests: the real App with all its real hooks, components and API modules.
// Only the network is faked: fetch answers from a small in-memory server and the
// SignalR connection is a fake hub the test can send server events through.

vi.mock('./api/raceHubApi', async importOriginal => ({
    ...(await importOriginal()),
    createRaceHubConnection: vi.fn()
}));

const ana = { id: 'u1', userName: 'ana' };
const snippet = { id: 'snippet-1', codeText: 'abcde', language: 'Python', difficulty: 'Easy' };
const recommendation = {
    snippetId: snippet.id,
    language: 'Python',
    difficulty: 'Easy',
    topic: 'Output',
    category: 'Starter',
    reason: 'Great starter challenge to establish your baseline.'
};

let server;
let hub;

function baseRoutes() {
    return {
        'GET /api/users/me': jsonResponse(ana),
        'POST /api/users/login': jsonResponse({ token: 'login-jwt', user: ana }),
        'GET /api/recommendations': jsonResponse([recommendation]),
        [`GET /api/codesnippets/${snippet.id}`]: jsonResponse(snippet),
        'POST /api/raceresults': jsonResponse({ id: 'result-1' }, { status: 201 }),
        'GET /api/import/rules': jsonResponse({
            supportedExtensions: ['.cs', '.py'],
            maxFileSizeBytes: 1048576
        })
    };
}

function signInWithStoredToken(token = 'stored-jwt') {
    localStorage.setItem(STORAGE_KEYS.AUTH_TOKEN, token);
}

function typeInChallenge(value) {
    fireEvent.change(screen.getByPlaceholderText('Start typing here...'), {
        target: { value }
    });
}

describe('App', () => {
    beforeEach(() => {
        localStorage.clear();
        server = createFakeServer(baseRoutes());
        vi.stubGlobal('fetch', server.fetch);
        hub = createFakeRaceHub('me');
        createRaceHubConnection.mockReturnValue(hub);
    });

    afterEach(() => {
        vi.unstubAllGlobals();
        window.history.replaceState(null, '', '/');
    });

    it('lets a guest log in and then shows their recommendations', async () => {
        render(<App />);

        fireEvent.change(await screen.findByLabelText('Username or email'), {
            target: { value: 'ana' }
        });
        fireEvent.change(screen.getByLabelText('Password'), { target: { value: 'Secret123!' } });
        fireEvent.submit(screen.getByRole('button', { name: 'Login' }).closest('form'));

        expect(await screen.findByRole('button', { name: "ana's profile" })).toBeInTheDocument();
        expect(await screen.findByText(recommendation.reason)).toBeInTheDocument();

        const [recommendationsRequest] = server.requestsTo('GET', '/api/recommendations');
        expect(recommendationsRequest.headers.Authorization).toBe('Bearer login-jwt');
        expect(localStorage.getItem(STORAGE_KEYS.AUTH_TOKEN)).toBe('login-jwt');
        // Logging in reconnects the race hub with the new token.
        await waitFor(() => expect(createRaceHubConnection).toHaveBeenLastCalledWith('login-jwt'));
    });

    it('plays a recommended challenge, saves it to the account and refreshes recommendations', async () => {
        signInWithStoredToken();
        render(<App />);

        fireEvent.click(await screen.findByRole('button', { name: 'Start Challenge' }));

        expect(
            await screen.findByRole('heading', { name: 'Typing Challenge' })
        ).toBeInTheDocument();
        expect(document.querySelector('.code-display')).toHaveTextContent('abcde');

        typeInChallenge('abcde');

        expect(await screen.findByText('Result saved to your account.')).toBeInTheDocument();
        const [save] = server.requestsTo('POST', '/api/raceresults');
        expect(save.headers.Authorization).toBe('Bearer stored-jwt');
        expect(save.body).toMatchObject({ codeSnippetId: snippet.id, accuracy: 100, mistakes: 0 });

        const recommendationLoadsBefore = server.requestsTo('GET', '/api/recommendations').length;
        fireEvent.click(screen.getByRole('button', { name: 'Back to Lobby' }));

        expect(await screen.findByText(recommendation.reason)).toBeInTheDocument();
        expect(server.requestsTo('GET', '/api/recommendations').length).toBeGreaterThan(
            recommendationLoadsBefore
        );
    });

    it('keeps the result when the session expired during the race', async () => {
        signInWithStoredToken();
        server.route('POST /api/raceresults', request =>
            request.headers.Authorization
                ? jsonResponse({}, { status: 401 })
                : jsonResponse({ id: 'guest-result' }, { status: 201 })
        );
        render(<App />);

        fireEvent.click(await screen.findByRole('button', { name: 'Start Challenge' }));
        await screen.findByRole('heading', { name: 'Typing Challenge' });
        typeInChallenge('abcde');

        expect(
            await screen.findByText(
                'Your session expired, so you were logged out. The result was saved as a guest.'
            )
        ).toBeInTheDocument();
        expect(server.requestsTo('POST', '/api/raceresults')).toHaveLength(2);
        expect(localStorage.getItem(STORAGE_KEYS.AUTH_TOKEN)).toBeNull();

        fireEvent.click(screen.getByRole('button', { name: 'Back to Lobby' }));
        expect(await screen.findByRole('heading', { name: 'Login' })).toBeInTheDocument();
    });

    it('explains when a recommended snippet no longer exists', async () => {
        signInWithStoredToken();
        server.route(`GET /api/codesnippets/${snippet.id}`, jsonResponse({}, { status: 404 }));
        render(<App />);

        fireEvent.click(await screen.findByRole('button', { name: 'Start Challenge' }));

        expect(
            await screen.findByText('Recommended code snippet is no longer available')
        ).toBeInTheDocument();
        fireEvent.click(screen.getByRole('button', { name: 'Back to Lobby' }));
        expect(await screen.findByText(recommendation.reason)).toBeInTheDocument();
    });

    it('drops a stored token the server no longer accepts', async () => {
        signInWithStoredToken('revoked-jwt');
        server.route('GET /api/users/me', jsonResponse({}, { status: 401 }));

        render(<App />);

        expect(await screen.findByRole('heading', { name: 'Login' })).toBeInTheDocument();
        expect(localStorage.getItem(STORAGE_KEYS.AUTH_TOKEN)).toBeNull();
        expect(server.requestsTo('GET', '/api/recommendations')).toHaveLength(0);
    });

    it('runs a multiplayer race from start to final standings', async () => {
        signInWithStoredToken();
        render(<App />);
        await screen.findByText(recommendation.reason);
        await waitFor(() => expect(hub.start).toHaveBeenCalled());

        const players = [
            {
                connectionId: 'me',
                userName: 'ana',
                progressPercentage: 0,
                wpm: 0,
                isFinished: false
            },
            {
                connectionId: 'c2',
                userName: 'ben',
                progressPercentage: 0,
                wpm: 0,
                isFinished: false
            }
        ];
        act(() => {
            hub.emit('GameStarted', {
                lobby: { id: 'ABC123', players },
                snippet: { id: snippet.id, codeText: 'abcde' }
            });
        });

        expect(
            await screen.findByRole('heading', { name: 'Typing Challenge' })
        ).toBeInTheDocument();
        expect(screen.getByRole('button', { name: 'Leave Race' })).toBeInTheDocument();

        hub.invoke.mockResolvedValue(undefined);
        typeInChallenge('abcde');
        expect(hub.invoke).toHaveBeenCalledWith('UpdateProgress', 'abcde');
        expect(screen.getByText('Waiting for other players to finish...')).toBeInTheDocument();

        // The server confirms the finish; only then is the result saved, with the server's WPM.
        act(() => {
            hub.emit('PlayerProgressUpdated', {
                connectionId: 'me',
                progressPercentage: 100,
                wpm: 41.7,
                isFinished: true
            });
        });
        await waitFor(() => expect(server.requestsTo('POST', '/api/raceresults')).toHaveLength(1));
        expect(server.requestsTo('POST', '/api/raceresults')[0].body.typingSpeed).toBe(42);

        act(() => {
            hub.emit('GameFinished', {
                id: 'ABC123',
                players: [
                    {
                        ...players[1],
                        progressPercentage: 100,
                        wpm: 50,
                        isFinished: true,
                        finishedAt: '2026-12-17T10:00:04Z'
                    },
                    {
                        ...players[0],
                        progressPercentage: 100,
                        wpm: 42,
                        isFinished: true,
                        finishedAt: '2026-12-17T10:00:06Z'
                    }
                ]
            });
        });

        expect(await screen.findByRole('heading', { name: 'Final Standings' })).toBeInTheDocument();
        const lanes = document.querySelectorAll('.multiplayer-player');
        expect(within(lanes[0]).getByText(/1\. ben/)).toBeInTheDocument();

        fireEvent.click(screen.getByRole('button', { name: 'Back to Lobby' }));
        expect(await screen.findByText(recommendation.reason)).toBeInTheDocument();
    });

    it('goes back to the lobby, not an imported challenge, after a multiplayer race', async () => {
        signInWithStoredToken();
        server.route(
            'POST /api/import',
            jsonResponse({
                fileName: 'main.py',
                language: 'Python',
                content: 'def a():\n    return 1',
                snippets: [{ code: 'def a():\n    return 1' }]
            })
        );
        const room = {
            id: 'ABC123',
            hostUserName: 'ana',
            hostConnectionId: 'me',
            players: [{ connectionId: 'me', userName: 'ana' }]
        };
        hub.invoke.mockResolvedValue(room);
        render(<App />);
        await screen.findByText(recommendation.reason);
        await waitFor(() => expect(hub.start).toHaveBeenCalled());

        // In a lobby, the player starts a challenge on an imported file.
        fireEvent.click(screen.getByRole('button', { name: 'Create Lobby' }));
        await screen.findByRole('heading', { name: 'Lobby' });
        await screen.findByText('Supported: .cs, .py (max 1 MB)');
        await act(async () => {
            fireEvent.change(document.querySelector('input[type="file"]'), {
                target: { files: [new File(['def a():\n    return 1'], 'main.py')] }
            });
        });
        fireEvent.click(await screen.findByRole('button', { name: 'Start Challenge' }));
        await waitFor(() =>
            expect(document.querySelector('.code-display')).toHaveTextContent(/def a\(\):/)
        );

        // The host starts a race, which replaces the imported challenge, and it finishes.
        act(() => {
            hub.emit('GameStarted', {
                lobby: room,
                snippet: { id: snippet.id, codeText: 'abcde' }
            });
        });
        await screen.findByRole('button', { name: 'Leave Race' });
        act(() => hub.emit('GameFinished', { id: 'ABC123', players: room.players }));
        typeInChallenge('abcde');
        fireEvent.click(await screen.findByRole('button', { name: 'Back to Lobby' }));

        expect(await screen.findByRole('heading', { name: 'Lobby' })).toBeInTheDocument();
        expect(screen.queryByPlaceholderText('Start typing here...')).not.toBeInTheDocument();
    });

    it('lets any visitor inspect another player profile from the leaderboard and lobby', async () => {
        const benProfile = {
            user: { id: 'u2', userName: 'ben', createdAt: '2026-12-01T00:00:00Z' },
            skillLevel: 'Intermediate',
            statistics: {
                totalRaces: 4,
                averageTypingSpeed: 64.5,
                averageAccuracy: 95.2,
                bestTypingSpeed: 72,
                bestAccuracy: 99,
                bestCompletionTime: '00:00:14',
                totalMistakes: 3
            },
            trend: [],
            languageStats: [],
            recentResults: [],
            leaderboardRank: {
                rank: 2,
                sortBy: 'TypingSpeed',
                language: 'Python',
                difficulty: 'Easy',
                topic: null
            }
        };
        server.route('GET /api/codesnippets/languages', jsonResponse(['Python']));
        server.route('GET /api/codesnippets/difficulties', jsonResponse(['Easy']));
        server.route('GET /api/codesnippets/topics', jsonResponse([]));
        server.route(
            'GET /api/leaderboard',
            jsonResponse([
                {
                    rank: 1,
                    userId: 'u2',
                    userName: 'ben',
                    raceResultId: 'r1',
                    typingSpeed: 72,
                    accuracy: 99,
                    completionTime: '00:00:14',
                    mistakes: 0,
                    createdAt: '2026-12-17T10:00:00Z'
                }
            ])
        );
        server.route('GET /api/users/u2/profile', jsonResponse(benProfile));

        render(<App />);

        fireEvent.click(screen.getByRole('button', { name: 'Leaderboard' }));
        fireEvent.click(await screen.findByRole('button', { name: 'ben' }));

        const dialog = await screen.findByRole('dialog');
        expect(within(dialog).getByText('Player profile')).toBeInTheDocument();
        expect(await within(dialog).findByText('Intermediate')).toBeInTheDocument();
        expect(within(dialog).queryByRole('button', { name: 'Logout' })).not.toBeInTheDocument();
    });
});
