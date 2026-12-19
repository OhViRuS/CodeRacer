import { act, fireEvent, render, screen } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import ForgotPasswordForm from './ForgotPasswordForm';
import { requestPasswordReset } from '../api/authApi';

vi.mock('../api/authApi', () => ({ requestPasswordReset: vi.fn() }));

function renderForm() {
    const onBackToLogin = vi.fn();
    render(<ForgotPasswordForm onBackToLogin={onBackToLogin} />);
    return { onBackToLogin };
}

async function submit(email) {
    fireEvent.change(screen.getByLabelText('Email'), { target: { value: email } });
    // fireEvent.submit skips the browser's own `required` checks, so the component's validation is tested.
    await act(async () => {
        fireEvent.submit(screen.getByRole('button', { name: 'Send reset link' }).closest('form'));
    });
}

describe('ForgotPasswordForm', () => {
    beforeEach(() => {
        requestPasswordReset.mockReset();
    });

    it('sends the trimmed email and shows the confirmation from the server', async () => {
        requestPasswordReset.mockResolvedValue(
            'If an account with that email address exists, a link was sent.'
        );
        renderForm();

        await submit('  ana@example.com  ');

        expect(requestPasswordReset).toHaveBeenCalledWith('ana@example.com');
        expect(screen.getByRole('heading', { name: 'Check your email' })).toBeInTheDocument();
        expect(screen.getByRole('status')).toHaveTextContent(
            'If an account with that email address exists'
        );
        expect(screen.queryByLabelText('Email')).not.toBeInTheDocument();
    });

    it('does not send a blank email', async () => {
        renderForm();

        await submit('   ');

        expect(requestPasswordReset).not.toHaveBeenCalled();
        expect(screen.getByText('Email cannot be empty')).toBeInTheDocument();
    });

    it('shows the error and keeps the form when the request fails', async () => {
        requestPasswordReset.mockRejectedValue(
            new Error('Unable to reach server. Try again later.')
        );
        renderForm();

        await submit('ana@example.com');

        expect(screen.getByText('Unable to reach server. Try again later.')).toBeInTheDocument();
        expect(screen.getByRole('button', { name: 'Send reset link' })).toBeEnabled();
    });

    it('disables the button while the request is running', async () => {
        let finish;
        requestPasswordReset.mockReturnValue(new Promise(resolve => (finish = resolve)));
        renderForm();

        await submit('ana@example.com');
        expect(screen.getByRole('button', { name: 'Sending...' })).toBeDisabled();

        await act(async () => finish('Sent.'));
        expect(screen.getByRole('heading', { name: 'Check your email' })).toBeInTheDocument();
    });

    it('goes back to login from the form and from the confirmation', async () => {
        requestPasswordReset.mockResolvedValue('Sent.');
        const { onBackToLogin } = renderForm();

        fireEvent.click(screen.getByRole('button', { name: 'Back to login' }));
        expect(onBackToLogin).toHaveBeenCalledTimes(1);

        await submit('ana@example.com');
        fireEvent.click(screen.getByRole('button', { name: 'Back to login' }));
        expect(onBackToLogin).toHaveBeenCalledTimes(2);
    });
});
