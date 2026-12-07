import '../styles/StatCard.css';

function StatCard({ label, value }) {
    return (
        <div className="stat-card">
            <span className="stat-value">{value}</span>
            <span className="stat-label">{label}</span>
        </div>
    );
}

export default StatCard;
