import { useState } from 'react';
import { requestPasswordReset } from '../api/authApi';

// Asks for a password reset link. The server answers the same way whether or not the address has
// an account, so this form shows the same confirmation either way.
function ForgotPasswordForm({ onBackToLogin }) {
    const [email, setEmail] = useState('');
    const [error, setError] = useState('');
    const [confirmation, setConfirmation] = useState('');
    const [isSubmitting, setIsSubmitting] = useState(false);

    async function handleSubmit(event) {
        event.preventDefault();

        const trimmedEmail = email.trim();

        if (!trimmedEmail) {
            setError('Email cannot be empty');
            return;
        }

        setError('');
        setIsSubmitting(true);

        try {
            setConfirmation(await requestPasswordReset(trimmedEmail));
        } catch (error) {
            setError(error.message);
        } finally {
            setIsSubmitting(false);
        }
    }

    if (confirmation) {
        return (
            <div className="auth-form">
                <h2>Check your email</h2>

                <p className="auth-success" role="status">
                    {confirmation}
                </p>
                <p className="auth-hint">
                    The link works once and expires after a short time. Check your spam folder if it
                    does not arrive.
                </p>

                <button className="primary-btn auth-submit" type="button" onClick={onBackToLogin}>
                    Back to login
                </button>
            </div>
        );
    }

    return (
        <form className="auth-form" onSubmit={handleSubmit}>
            <h2>Forgot password</h2>

            <p className="auth-hint">
                Enter the email address of your account and we will send you a link to choose a new
                password.
            </p>

            <label className="auth-field">
                <span>Email</span>
                <input
                    type="email"
                    value={email}
                    onChange={event => setEmail(event.target.value)}
                    maxLength={320}
                    autoComplete="email"
                    required
                />
            </label>

            {error && <p className="auth-error">{error}</p>}

            <button className="primary-btn auth-submit" type="submit" disabled={isSubmitting}>
                {isSubmitting ? 'Sending...' : 'Send reset link'}
            </button>

            <button className="auth-link-btn" type="button" onClick={onBackToLogin}>
                Back to login
            </button>
        </form>
    );
}

export default ForgotPasswordForm;
