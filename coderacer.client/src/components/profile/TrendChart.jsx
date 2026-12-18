const WIDTH = 520;
const HEIGHT = 170;

// Turns values into SVG points across the chart, scaled so `maximum` reaches near the top.
function toPoints(points, getValue, maximum) {
    return points.map((point, index) => ({
        x: (index / (points.length - 1)) * WIDTH,
        y: HEIGHT - (getValue(point) / maximum) * (HEIGHT - 20)
    }));
}

function asPolyline(coordinates) {
    return coordinates.map(({ x, y }) => `${x},${y}`).join(' ');
}

// Typing speed and accuracy of the latest races as two lines, oldest on the left.
function TrendChart({ points }) {
    if (points.length < 2) {
        return (
            <p className="profile-muted">Complete at least two races to see your progress chart.</p>
        );
    }

    const maximumSpeed = Math.max(...points.map(point => point.typingSpeed), 1);
    const speed = toPoints(points, point => point.typingSpeed, maximumSpeed);
    const accuracy = toPoints(points, point => point.accuracy, 100);

    return (
        <div>
            <svg
                className="profile-chart"
                viewBox={`0 0 ${WIDTH} ${HEIGHT}`}
                role="img"
                aria-label="Typing speed and accuracy trend"
            >
                <polyline
                    points={asPolyline(speed)}
                    fill="none"
                    stroke="#f59e0b"
                    strokeWidth="4"
                    strokeLinecap="round"
                    strokeLinejoin="round"
                />
                <polyline
                    points={asPolyline(accuracy)}
                    fill="none"
                    stroke="#60a5fa"
                    strokeWidth="4"
                    strokeLinecap="round"
                    strokeLinejoin="round"
                />
                {points.map((point, index) => (
                    <g key={`${point.date}-${index}`}>
                        <circle cx={speed[index].x} cy={speed[index].y} r="5" fill="#fed7aa" />
                        <circle
                            cx={accuracy[index].x}
                            cy={accuracy[index].y}
                            r="5"
                            fill="#bfdbfe"
                        />
                    </g>
                ))}
            </svg>
            <div className="profile-chart-legend">
                <span>
                    <i className="chart-key chart-key-speed" />
                    Typing speed (WPM)
                </span>
                <span>
                    <i className="chart-key chart-key-accuracy" />
                    Accuracy (%)
                </span>
            </div>
            <div className="profile-chart-labels">
                <span>Earliest result shown</span>
                <span>Most recent result</span>
            </div>
        </div>
    );
}

export default TrendChart;
