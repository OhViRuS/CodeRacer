import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import RaceResults from './RaceResults';

// These check the values and labels, not the exact markup,
// so a restyle of the results screen does not break them.
describe('RaceResults', () => {
    it('shows the race time, speed, accuracy and mistakes', () => {
        const { container } = render(
            <RaceResults time={12.34} wpm={85} accuracy={92} mistakes={7} />
        );

        expect(screen.getByRole('heading', { name: 'Race Results' }))
            .toBeInTheDocument();

        const text = container.textContent;

        expect(text).toMatch(/Time/);
        expect(text).toMatch(/12\.3\s?s/);
        expect(text).toMatch(/WPM/);
        expect(text).toMatch(/85/);
        expect(text).toMatch(/Accuracy/);
        expect(text).toMatch(/92%/);
        expect(text).toMatch(/Mistakes/);
        // 7 appears in no other value, so this fails if mistakes are missing.
        expect(text).toMatch(/7/);
    });

    it('rounds the time to one decimal place', () => {
        const { container } = render(
            <RaceResults time={7.06} wpm={0} accuracy={100} mistakes={0} />
        );

        expect(container.textContent).toMatch(/7\.1\s?s/);
    });
});
