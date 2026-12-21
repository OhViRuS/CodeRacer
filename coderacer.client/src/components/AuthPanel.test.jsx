import { act, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import AuthPanel from './AuthPanel';
import {
    fetchPasswordResetAvailability,
    requestPasswordReset,
    resetPassword
} from '../api/authApi';

vi.mock('../api/authApi', () => ({
    fetchPasswordResetAvailability: vi.fn().mockResolvedValue(true),
    requestPasswordReset: vi.fn(),
    resetPassword: vi.fn()
}));

// AuthPanel switches between LoginForm and RegisterForm, so these tests cover all three.

function renderPanel(props = {}) {
    const handlers = {
        onLogin: vi.fn().mockResolvedValue({ userName: 'ana' }),
        onRegister: vi.fn().mockResolvedValue({ userName: 'ana' }),
        onLogout: vi.fn()
    };

    const view = render(<AuthPanel user={null} isLoading={false} {...handlers} {...props} />);
    return { ...view, ...handlers };
}

function type(label, value) {
    fireEvent.change(screen.getByLabelText(label), { target: { value } });
}

function submit(buttonName) {
    // fireEvent.submit skips the browser's own `required` checks, so the
    // component's validation is what is tested here.
    fireEvent.submit(screen.getByRole('button', { name: buttonName }).closest('form'));
}

describe('AuthPanel', () => {
    it('shows a loading message while the session is restored', () => {
        renderPanel({ isLoading: true });

        expect(screen.getByText('Loading user...')).toBeInTheDocument();
        expect(screen.queryByRole('heading', { name: 'Login' })).not.toBeInTheDocument();
    });

    it('shows who is signed in and logs out', () => {
        const { onLogout } = renderPanel({ user: { userName: 'ana' } });

        expect(screen.getByText('ana')).toBeInTheDocument();
        fireEvent.click(screen.getByRole('button', { name: 'Logout' }));

        expect(onLogout).toHaveBeenCalledTimes(1);
    });

    it('switches between login and registration', () => {
        renderPanel();

        expect(screen.getByRole('heading', { name: 'Login' })).toBeInTheDocument();

        fireEvent.click(screen.getByRole('button', { name: 'Create account' }));
        expect(screen.getByRole('heading', { name: 'Create account' })).toBeInTheDocument();

        fireEvent.click(screen.getByRole('button', { name: 'Back to login' }));
        expect(screen.getByRole('heading', { name: 'Login' })).toBeInTheDocument();
    });
});

describe('LoginForm (through AuthPanel)', () => {
    it('trims the user name or email before logging in', async () => {
        const { onLogin } = renderPanel();

        type('Username or email', '  ana@example.com  ');
        type('Password', ' Secret123! ');
        await act(async () => submit('Login'));

        // The password is sent exactly as typed: spaces can be part of it.
        expect(onLogin).toHaveBeenCalledWith('ana@example.com', ' Secret123! ');
    });

    it('does not send a blank user name', async () => {
        const { onLogin } = renderPanel();

        type('Username or email', '   ');
        type('Password', 'Secret123!');
        await act(async () => submit('Login'));

        expect(onLogin).not.toHaveBeenCalled();
        expect(screen.getByText('Username or email cannot be empty')).toBeInTheDocument();
    });

    it('shows the server error when login fails', async () => {
        const { onLogin } = renderPanel();
        onLogin.mockRejectedValue(new Error('Invalid username or password'));

        type('Username or email', 'ana');
        type('Password', 'wrong');
        await act(async () => submit('Login'));

        expect(screen.getByText('Invalid username or password')).toBeInTheDocument();
        expect(screen.getByRole('button', { name: 'Login' })).toBeEnabled();
    });

    it('disables the button while logging in', async () => {
        let resolveLogin;
        const { onLogin } = renderPanel();
        onLogin.mockImplementation(
            () =>
                new Promise(resolve => {
                    resolveLogin = resolve;
                })
        );

        type('Username or email', 'ana');
        type('Password', 'Secret123!');
        await act(async () => submit('Login'));

        expect(screen.getByRole('button', { name: 'Logging in...' })).toBeDisabled();

        await act(async () => resolveLogin({ userName: 'ana' }));
        expect(screen.getByRole('button', { name: 'Login' })).toBeEnabled();
    });
});

describe('RegisterForm (through AuthPanel)', () => {
    function openRegister() {
        const handlers = renderPanel();
        fireEvent.click(screen.getByRole('button', { name: 'Create account' }));
        return handlers;
    }

    function fillForm({
        userName = 'ana',
        email = 'ana@example.com',
        password = 'Secret123!',
        confirmPassword = 'Secret123!'
    } = {}) {
        type('Username', userName);
        type('Email', email);
        type('Password', password);
        type('Confirm password', confirmPassword);
    }

    it('registers with trimmed user name and email', async () => {
        const { onRegister } = openRegister();

        fillForm({ userName: '  ana  ', email: ' ana@example.com ' });
        await act(async () => submit('Register'));

        expect(onRegister).toHaveBeenCalledWith(
            'ana',
            'ana@example.com',
            'Secret123!',
            'Secret123!'
        );
    });

    it.each([
        [{ userName: '  ' }, 'Username cannot be empty'],
        [{ email: '  ' }, 'Email cannot be empty'],
        [{ confirmPassword: 'Different1!' }, 'Passwords do not match']
    ])('rejects %o before calling the server', async (fields, message) => {
        const { onRegister } = openRegister();

        fillForm(fields);
        await act(async () => submit('Register'));

        expect(onRegister).not.toHaveBeenCalled();
        expect(screen.getByText(message)).toBeInTheDocument();
    });

    it('shows the server error when registration fails', async () => {
        const { onRegister } = openRegister();
        onRegister.mockRejectedValue(new Error('User name is already taken'));

        fillForm();
        await act(async () => submit('Register'));

        expect(screen.getByText('User name is already taken')).toBeInTheDocument();
    });

    it('keeps the browser checks for user name, email and password length', () => {
        openRegister();

        expect(screen.getByLabelText('Username')).toHaveAttribute('pattern', '[^@]+');
        expect(screen.getByLabelText('Email')).toHaveAttribute('type', 'email');
        expect(screen.getByLabelText('Password')).toHaveAttribute('minLength', '8');
    });
});

describe('forgotten password (through AuthPanel)', () => {
    afterEach(() => {
        window.history.replaceState(null, '', '/');
    });

    it('hides "Forgot password?" when the server cannot send reset emails', async () => {
        fetchPasswordResetAvailability.mockResolvedValueOnce(false);

        renderPanel();
        await act(async () => {});

        expect(screen.getByRole('heading', { name: 'Login' })).toBeInTheDocument();
        expect(screen.queryByRole('button', { name: 'Forgot password?' })).not.toBeInTheDocument();
    });

    it('opens the forgot password form from the login form and comes back', async () => {
        renderPanel();

        fireEvent.click(await screen.findByRole('button', { name: 'Forgot password?' }));
        expect(screen.getByRole('heading', { name: 'Forgot password' })).toBeInTheDocument();

        fireEvent.click(screen.getByRole('button', { name: 'Back to login' }));
        expect(screen.getByRole('heading', { name: 'Login' })).toBeInTheDocument();
    });

    it('requests a reset link for the typed email', async () => {
        requestPasswordReset.mockResolvedValue('A link was sent if the account exists.');
        renderPanel();

        fireEvent.click(await screen.findByRole('button', { name: 'Forgot password?' }));
        type('Email', 'ana@example.com');
        await act(async () => submit('Send reset link'));

        expect(requestPasswordReset).toHaveBeenCalledWith('ana@example.com');
        expect(screen.getByText('A link was sent if the account exists.')).toBeInTheDocument();
    });

    it('opens the set new password form for a reset link and takes the token out of the URL', () => {
        window.history.replaceState(null, '', '/?reset=link-token');

        renderPanel();

        expect(screen.getByRole('heading', { name: 'Set new password' })).toBeInTheDocument();
        expect(window.location.search).toBe('');
    });

    it('changes the password with the token from the link, then shows the login form with a notice', async () => {
        resetPassword.mockResolvedValue(undefined);
        window.history.replaceState(null, '', '/?reset=link-token');
        renderPanel();

        type('New password', 'NewPassword123');
        type('Confirm new password', 'NewPassword123');
        await act(async () => submit('Set new password'));

        expect(resetPassword).toHaveBeenCalledWith(
            'link-token',
            'NewPassword123',
            'NewPassword123'
        );
        expect(screen.getByRole('heading', { name: 'Login' })).toBeInTheDocument();
        expect(screen.getByRole('status')).toHaveTextContent('Your password was changed');
    });

    it('lets the user ask for a new link when the old one does not work', async () => {
        window.history.replaceState(null, '', '/?reset=old-token');
        renderPanel();

        fireEvent.click(await screen.findByRole('button', { name: 'Request a new link' }));

        expect(screen.getByRole('heading', { name: 'Forgot password' })).toBeInTheDocument();
    });

    it('shows the reset form to a signed-in user who opens a reset link', () => {
        window.history.replaceState(null, '', '/?reset=link-token');

        renderPanel({ user: { userName: 'ana' } });

        expect(screen.getByRole('heading', { name: 'Set new password' })).toBeInTheDocument();
        expect(window.location.search).toBe('');
    });

    it('goes back to the signed-in card with a notice after a signed-in user resets the password', async () => {
        resetPassword.mockResolvedValue(undefined);
        window.history.replaceState(null, '', '/?reset=link-token');
        renderPanel({ user: { userName: 'ana' } });

        type('New password', 'NewPassword123');
        type('Confirm new password', 'NewPassword123');
        await act(async () => submit('Set new password'));

        expect(screen.getByText('ana')).toBeInTheDocument();
        expect(screen.getByRole('status')).toHaveTextContent('Your password was changed');
    });

    it('does not offer a new link on the reset form when the server cannot send emails', async () => {
        fetchPasswordResetAvailability.mockResolvedValueOnce(false);
        window.history.replaceState(null, '', '/?reset=old-token');

        renderPanel();
        await act(async () => {});

        expect(screen.getByRole('button', { name: 'Set new password' })).toBeInTheDocument();
        expect(
            screen.queryByRole('button', { name: 'Request a new link' })
        ).not.toBeInTheDocument();
    });

    it('lets a signed-in user ask for a new link and come back to the signed-in card', async () => {
        window.history.replaceState(null, '', '/?reset=old-token');
        renderPanel({ user: { userName: 'ana' } });

        fireEvent.click(await screen.findByRole('button', { name: 'Request a new link' }));
        expect(screen.getByRole('heading', { name: 'Forgot password' })).toBeInTheDocument();

        fireEvent.click(screen.getByRole('button', { name: 'Back to login' }));
        expect(screen.getByText('ana')).toBeInTheDocument();
        expect(screen.queryByRole('heading', { name: 'Forgot password' })).not.toBeInTheDocument();
    });

    it('shows the signed-in card after registering, not the "Create account" form', () => {
        const { rerender, onLogin, onRegister, onLogout } = renderPanel();
        fireEvent.click(screen.getByRole('button', { name: 'Create account' }));
        expect(screen.getByRole('heading', { name: 'Create account' })).toBeInTheDocument();

        // The parent signs the new user in, which sets the user prop
        rerender(
            <AuthPanel
                user={{ userName: 'ana' }}
                isLoading={false}
                onLogin={onLogin}
                onRegister={onRegister}
                onLogout={onLogout}
            />
        );

        expect(screen.getByText('ana')).toBeInTheDocument();
        expect(screen.queryByRole('heading', { name: 'Create account' })).not.toBeInTheDocument();
    });

    it('shows the login form after logging out, even if the user registered in this session', () => {
        const { rerender, onLogin, onRegister, onLogout } = renderPanel();
        fireEvent.click(screen.getByRole('button', { name: 'Create account' }));
        rerender(
            <AuthPanel
                user={{ userName: 'ana' }}
                isLoading={false}
                onLogin={onLogin}
                onRegister={onRegister}
                onLogout={onLogout}
            />
        );

        fireEvent.click(screen.getByRole('button', { name: 'Logout' }));
        rerender(
            <AuthPanel
                user={null}
                isLoading={false}
                onLogin={onLogin}
                onRegister={onRegister}
                onLogout={onLogout}
            />
        );

        expect(onLogout).toHaveBeenCalledTimes(1);
        expect(screen.getByRole('heading', { name: 'Login' })).toBeInTheDocument();
    });
});
