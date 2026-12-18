import { describe, expect, it } from 'vitest';
import { createResponseError } from './apiErrors';
import { jsonResponse, textResponse } from '../test/http';

describe('createResponseError', () => {
    it('uses the message from the response body and keeps the status', async () => {
        const error = await createResponseError(
            jsonResponse({ message: 'Lobby is full' }, { status: 409 }),
            'Fallback'
        );

        expect(error.message).toBe('Lobby is full');
        expect(error.status).toBe(409);
    });

    it('joins ASP.NET validation errors into one message', async () => {
        const error = await createResponseError(
            jsonResponse(
                {
                    errors: {
                        Email: ['Email is required.'],
                        Password: ['Password is too short.', 'Password needs a digit.']
                    }
                },
                { status: 400 }
            ),
            'Fallback'
        );

        expect(error.message).toBe(
            'Email is required. Password is too short. Password needs a digit.'
        );
    });

    it('uses the fallback when the body has neither a message nor errors', async () => {
        const error = await createResponseError(jsonResponse({}, { status: 404 }), 'Not here');

        expect(error.message).toBe('Not here');
    });

    it('uses the fallback when the body is not JSON', async () => {
        const error = await createResponseError(textResponse({ status: 400 }), 'Bad request');

        expect(error.message).toBe('Bad request');
        expect(error.status).toBe(400);
    });

    it('hides server error details behind a generic message', async () => {
        const error = await createResponseError(
            jsonResponse({ message: 'NullReferenceException at ...' }, { status: 500 }),
            'Fallback'
        );

        expect(error.message).toBe('Server error, try again later');
        expect(error.status).toBe(500);
    });
});
