import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import FilterButtonGroup from './FilterButtonGroup';

const options = [
    { value: null, label: 'Any' },
    { value: 'Easy', label: 'Easy' },
    { value: 'Hard', label: 'Hard' }
];

function renderGroup(props = {}) {
    const onSelect = vi.fn();
    render(
        <FilterButtonGroup
            options={options}
            selected="Easy"
            onSelect={onSelect}
            buttonClassName={isSelected => (isSelected ? 'on' : 'off')}
            className="group"
            {...props}
        />
    );
    return { onSelect };
}

describe('FilterButtonGroup', () => {
    it('marks only the selected option as pressed, with the caller’s classes', () => {
        renderGroup();

        expect(screen.getByRole('button', { name: 'Easy' })).toHaveAttribute(
            'aria-pressed',
            'true'
        );
        expect(screen.getByRole('button', { name: 'Easy' })).toHaveClass('on');
        expect(screen.getByRole('button', { name: 'Hard' })).toHaveAttribute(
            'aria-pressed',
            'false'
        );
        expect(screen.getByRole('button', { name: 'Hard' })).toHaveClass('off');
        expect(document.querySelector('.group')).not.toBeNull();
    });

    it('treats null as a real option such as "Any"', () => {
        const { onSelect } = renderGroup({ selected: null });

        expect(screen.getByRole('button', { name: 'Any' })).toHaveAttribute('aria-pressed', 'true');

        fireEvent.click(screen.getByRole('button', { name: 'Hard' }));
        fireEvent.click(screen.getByRole('button', { name: 'Any' }));

        expect(onSelect.mock.calls).toEqual([['Hard'], [null]]);
    });

    it('uses plain buttons, so it never submits a surrounding form', () => {
        renderGroup();

        for (const button of screen.getAllByRole('button')) {
            expect(button).toHaveAttribute('type', 'button');
        }
    });
});
