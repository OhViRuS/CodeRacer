// A row of toggle buttons where one option is selected (aria-pressed marks it).
// Used by every filter in the app: language, difficulty, topic and the leaderboard filters,
// so their look comes from the caller and their behaviour stays the same everywhere.
//   options: [{ value, label }]; a value of null stands for "any" / "all".
//   buttonClassName(isSelected): the CSS classes for one button.
function FilterButtonGroup({ options, selected, onSelect, buttonClassName, className }) {
    return (
        <div className={className}>
            {options.map(option => {
                const isSelected = selected === option.value;

                return (
                    <button
                        key={option.value ?? 'any'}
                        type="button"
                        className={buttonClassName(isSelected)}
                        aria-pressed={isSelected}
                        onClick={() => onSelect(option.value)}
                    >
                        {option.label}
                    </button>
                );
            })}
        </div>
    );
}

export default FilterButtonGroup;
