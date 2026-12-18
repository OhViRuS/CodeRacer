// Builds the small part of a fetch Response that the API modules read.
export function jsonResponse(body, { status = 200 } = {}) {
    return {
        ok: status >= 200 && status < 300,
        status,
        json: async () => body
    };
}

// A response whose body is not JSON, so response.json() rejects.
export function textResponse({ status = 200 } = {}) {
    return {
        ok: status >= 200 && status < 300,
        status,
        json: async () => {
            throw new SyntaxError('Unexpected token');
        }
    };
}
