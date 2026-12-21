import { useState } from 'react';
import { resetPassword } from '../api/authApi';

const MIN_PASSWORD_LENGTH = 8;

// The "Set new password" form that the link in the reset email opens.
function ResetPasswordForm({ token, onSuccess, onRequestNewLink }) {
    const [newPassword, setNewPassword] = useState('');
    const [confirmPassword, setConfirmPassword] = useState('');
    const [error, setError] = useState('');
    const [isSubmitting, setIsSubmitting] = useState(false);

    async function handleSubmit(event) {
        event.preventDefault();

        if (newPassword.length < MIN_PASSWORD_LENGTH) {
            setError(`Password must be at least ${MIN_PASSWORD_LENGTH} characters`);
            return;
        }

        if (newPassword !== confirmPassword) {
            setError('Passwords do not match');
            return;
        }

        setError('');
        setIsSubmitting(true);

        try {
            await resetPassword(token, newPassword, confirmPassword);
            onSuccess();
        } catch (error) {
            setError(error.message);
            setIsSubmitting(false);
        }
    }

    return (
        <form className="auth-form" onSubmit={handleSubmit}>
            <h2>Set new password</h2>

            <label className="auth-field">
                <span>New password</span>
                <input
                    type="password"
                    value={newPassword}
                    onChange={event => setNewPassword(event.target.value)}
                    minLength={MIN_PASSWORD_LENGTH}
                    autoComplete="new-password"
                    required
                />
            </label>

            <label className="auth-field">
                <span>Confirm new password</span>
                <input
                    type="password"
                    value={confirmPassword}
                    onChange={event => setConfirmPassword(event.target.value)}
                    minLength={MIN_PASSWORD_LENGTH}
                    autoComplete="new-password"
                    required
                />
            </label>

            {error && <p className="auth-error">{error}</p>}

            <button className="primary-btn auth-submit" type="submit" disabled={isSubmitting}>
                {isSubmitting ? 'Saving...' : 'Set new password'}
            </button>

            {/* Only offered when a new link can be emailed. Disabled while saving: a late answer would
                otherwise change the form the user moved to. */}
            {onRequestNewLink && (
                <button
                    className="auth-link-btn"
                    type="button"
                    onClick={onRequestNewLink}
                    disabled={isSubmitting}
                >
                    Request a new link
                </button>
            )}
        </form>
    );
}

export default ResetPasswordForm;
