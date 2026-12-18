// The page layout every challenge uses: the brand heading above the challenge.
function ChallengeScreen({ children }) {
    return (
        <div className="center-container">
            <h1 className="brand">CodeRacer</h1>

            {children}
        </div>
    );
}

export default ChallengeScreen;
