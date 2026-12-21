import { act, fireEvent, render, screen } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import ResetPasswordForm from './ResetPasswordForm';
import { resetPassword } from '../api/authApi';

vi.mock('../api/authApi', () => ({ resetPassword: vi.fn() }));

function renderForm() {
    const handlers = { onSuccess: vi.fn(), onRequestNewLink: vi.fn() };
    render(<ResetPasswordForm token="the-token" {...handlers} />);
    return handlers;
}

async function submit(password, confirmation = password) {
    fireEvent.change(screen.getByLabelText('New password'), { target: { value: password } });
    fireEvent.change(screen.getByLabelText('Confirm new password'), {
        target: { value: confirmation }
    });
    await act(async () => {
        fireEvent.submit(screen.getByRole('button', { name: 'Set new password' }).closest('form'));
    });
}

describe('ResetPasswordForm', () => {
    beforeEach(() => {
        resetPassword.mockReset();
    });

    it('sends the token and the new password, then reports success', async () => {
        resetPassword.mockResolvedValue(undefined);
        const { onSuccess } = renderForm();

        await submit('NewPassword123');

        expect(resetPassword).toHaveBeenCalledWith('the-token', 'NewPassword123', 'NewPassword123');
        expect(onSuccess).toHaveBeenCalledTimes(1);
    });

    it('does not send passwords that do not match', async () => {
        const { onSuccess } = renderForm();

        await submit('NewPassword123', 'Different12345');

        expect(resetPassword).not.toHaveBeenCalled();
        expect(onSuccess).not.toHaveBeenCalled();
        expect(screen.getByText('Passwords do not match')).toBeInTheDocument();
    });

    it('does not send a password that is too short', async () => {
        renderForm();

        await submit('short');

        expect(resetPassword).not.toHaveBeenCalled();
        expect(screen.getByText('Password must be at least 8 characters')).toBeInTheDocument();
    });

    it('shows the server error for an invalid or used link and lets the user try again', async () => {
        resetPassword.mockRejectedValue(
            new Error('This password reset link is invalid or has expired.')
        );
        const { onSuccess } = renderForm();

        await submit('NewPassword123');

        expect(
            screen.getByText('This password reset link is invalid or has expired.')
        ).toBeInTheDocument();
        expect(onSuccess).not.toHaveBeenCalled();
        expect(screen.getByRole('button', { name: 'Set new password' })).toBeEnabled();
    });

    it('offers to request a new link', () => {
        const { onRequestNewLink } = renderForm();

        fireEvent.click(screen.getByRole('button', { name: 'Request a new link' }));

        expect(onRequestNewLink).toHaveBeenCalledTimes(1);
    });

    it('does not offer a new link when none can be emailed', () => {
        render(<ResetPasswordForm token="the-token" onSuccess={vi.fn()} />);

        expect(
            screen.queryByRole('button', { name: 'Request a new link' })
        ).not.toBeInTheDocument();
    });

    it('disables "Request a new link" while the password is being saved', async () => {
        let finishSaving;
        resetPassword.mockReturnValue(
            new Promise(resolve => {
                finishSaving = resolve;
            })
        );
        const { onRequestNewLink, onSuccess } = renderForm();

        await submit('NewPassword123');

        const newLinkButton = screen.getByRole('button', { name: 'Request a new link' });
        expect(newLinkButton).toBeDisabled();
        fireEvent.click(newLinkButton);
        expect(onRequestNewLink).not.toHaveBeenCalled();

        await act(async () => finishSaving());
        expect(onSuccess).toHaveBeenCalledTimes(1);
    });

    it('enables "Request a new link" again when saving fails', async () => {
        resetPassword.mockRejectedValue(
            new Error('This password reset link is invalid or has expired.')
        );
        renderForm();

        await submit('NewPassword123');

        expect(screen.getByRole('button', { name: 'Request a new link' })).toBeEnabled();
    });
});
