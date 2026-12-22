import { useEffect, useState } from 'react';
import ForgotPasswordForm from './ForgotPasswordForm';
import LoginForm from './LoginForm';
import RegisterForm from './RegisterForm';
import ResetPasswordForm from './ResetPasswordForm';
import { clearPasswordResetTokenFromUrl, getPasswordResetToken } from '../utils/passwordResetLink';
import usePasswordResetAvailability from '../hooks/usePasswordResetAvailability';

// Switches between login, registration and the forgotten password steps. A reset link from an
// email (?reset=TOKEN) opens the "Set new password" form; its token is kept here and taken out of
// the address bar.
function AuthPanel({ user, isLoading, onLogin, onRegister, onLogout }) {
    const [resetToken, setResetToken] = useState(() => getPasswordResetToken());
    const [mode, setMode] = useState(resetToken ? 'reset' : 'login');
    const [notice, setNotice] = useState('');
    const canResetPassword = usePasswordResetAvailability();

    useEffect(() => {
        if (resetToken) {
            clearPasswordResetTokenFromUrl();
        }
    }, [resetToken]);

    if (isLoading) {
        return (
            <div className="auth-card">
                <p className="auth-status">Loading user...</p>
            </div>
        );
    }

    // The signed-in card shows in every mode except the reset steps: a reset link opened by a
    // signed-in user still shows its form, because hiding it without a word would lose the link.
    // (After registering, the mode is still 'register', so it cannot be limited to 'login'.)
    if (user && mode !== 'reset' && mode !== 'forgot') {
        return (
            <>
                <div className="auth-card auth-user">
                    <div>
                        <span className="auth-label">Signed in as</span>
                        <strong>{user.userName}</strong>
                    </div>

                    <button
                        className="secondary-btn"
                        type="button"
                        onClick={() => {
                            setNotice('');
                            setMode('login');
                            onLogout();
                        }}
                    >
                        Logout
                    </button>
                </div>

                {notice && (
                    <p className="auth-success" role="status">
                        {notice}
                    </p>
                )}
            </>
        );
    }

    function showLogin() {
        setNotice('');
        setMode('login');
    }

    return (
        <div className="auth-card">
            {mode === 'register' && (
                <RegisterForm onRegister={onRegister} onSwitchToLogin={showLogin} />
            )}

            {mode === 'forgot' && <ForgotPasswordForm onBackToLogin={showLogin} />}

            {mode === 'reset' && (
                <ResetPasswordForm
                    token={resetToken}
                    onSuccess={() => {
                        setResetToken(null);
                        setNotice('Your password was changed.');
                        setMode('login');
                    }}
                    // Hidden when no email could arrive, like "Forgot password?" on the login form.
                    onRequestNewLink={
                        canResetPassword
                            ? () => {
                                  setResetToken(null);
                                  setMode('forgot');
                              }
                            : undefined
                    }
                />
            )}

            {mode === 'login' && (
                <LoginForm
                    onLogin={onLogin}
                    notice={notice}
                    // Hidden when no email could arrive, for example without a mail service.
                    onForgotPassword={
                        canResetPassword
                            ? () => {
                                  setNotice('');
                                  setMode('forgot');
                              }
                            : undefined
                    }
                    onSwitchToRegister={() => {
                        setNotice('');
                        setMode('register');
                    }}
                />
            )}
        </div>
    );
}

export default AuthPanel;
