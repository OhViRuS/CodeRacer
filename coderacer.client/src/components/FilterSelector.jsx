import FilterButtonGroup from './FilterButtonGroup';

function selectorButtonClass(isSelected) {
    return isSelected ? 'primary-btn selected' : 'secondary-btn';
}

// A titled filter group in the lobby: an optional error and one button per choice.
// The language, difficulty and topic selectors are this component with their own options.
function FilterSelector({ title, error, options, selected, onSelect }) {
    return (
        <div className="filter-group">
            <h3>{title}</h3>

            {error && <p className="filter-error">{error}</p>}

            <FilterButtonGroup
                className="button-container wrap-buttons"
                buttonClassName={selectorButtonClass}
                options={options}
                selected={selected}
                onSelect={onSelect}
            />
        </div>
    );
}

export default FilterSelector;
