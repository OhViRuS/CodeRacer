import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import SaveStatus from './SaveStatus';

describe('SaveStatus', () => {
    it('shows nothing before the race is finished', () => {
        const { container } = render(<SaveStatus status="idle" />);

        expect(container).toBeEmptyDOMElement();
    });

    it.each([
        ['saving', 'Saving result...'],
        ['saved', 'Result saved to your account.'],
        ['guest', 'Result saved as a guest. Log in to track your statistics.'],
        ['skipped', 'Results for imported code are not saved yet.']
    ])('explains the %s state', (status, text) => {
        render(<SaveStatus status={status} />);

        expect(screen.getByRole('status')).toHaveTextContent(text);
    });

    it('tells the player their session expired and the result was kept', () => {
        render(<SaveStatus status="guest" sessionExpired />);

        expect(screen.getByRole('status')).toHaveTextContent(
            'Your session expired, so you were logged out. The result was saved as a guest.'
        );
    });

    it('shows the failure reason and a retry button when retrying can help', () => {
        const onRetry = vi.fn();
        render(
            <SaveStatus
                status="failed"
                message="Server error, try again later"
                canRetry
                onRetry={onRetry}
            />
        );

        expect(screen.getByRole('status')).toHaveTextContent(
            'Could not save the result: Server error, try again later'
        );
        fireEvent.click(screen.getByRole('button', { name: 'Try again' }));
        expect(onRetry).toHaveBeenCalledTimes(1);
    });

    it('hides the retry button when the failure is permanent', () => {
        render(<SaveStatus status="failed" message="Invalid result" canRetry={false} />);

        expect(screen.queryByRole('button', { name: 'Try again' })).not.toBeInTheDocument();
    });
});
