import { useEffect, useState } from "react";

type CategoryStats = {
  category: string;
  totalScore: number;
  gamesPlayed: number;
  totalQuestions: number;
  correctAnswers: number;
  totalAnswerTimeSeconds: number;
  bestStreak: number | null;
};

type UserPageProps = {
  username: string;
  onBack: () => void;
  onLogout: () => void;
};

type GameMode = "all" | "single" | "multi";

function UserPage({ username, onBack, onLogout }: UserPageProps) {
  const [mode, setMode] = useState<GameMode>("all");
  const [outcomes, setOutcomes] = useState<{
    username: string;
    wins: number;
    losses: number;
  } | null>(null);
  const [outcomeError, setOutcomeError] = useState<string | null>(null);

  useEffect(() => {
    if (mode !== "multi") return;
    let active = true;
    fetch(`/api/stats/${encodeURIComponent(username)}/multiplayer-outcomes`)
      .then((response) => {
        if (!response.ok)
          throw new Error("Nepavyko gauti pergalių statistikos.");
        return response.json() as Promise<{ wins: number; losses: number }>;
      })
      .then((data) => {
        if (active) {
          setOutcomes({ username, ...data });
          setOutcomeError(null);
        }
      })
      .catch(() => {
        if (active) setOutcomeError("Nepavyko gauti pergalių statistikos.");
      });
    return () => {
      active = false;
    };
  }, [username, mode]);

  const [response, setResponse] = useState<{
    username: string;
    mode: GameMode;
    stats: CategoryStats[];
    error: string;
  } | null>(null);

  const current =
    response?.username === username && response.mode === mode ? response : null;

  const stats = current?.stats ?? [];
  const loading = current === null;
  const error = current?.error ?? "";

  useEffect(() => {
    let active = true;

    fetch(`/api/stats/${encodeURIComponent(username)}/by-mode?mode=${mode}`)
      .then((response) => {
        if (!response.ok) {
          throw new Error("Nepavyko gauti statistikos.");
        }

        return response.json();
      })
      .then((data: CategoryStats[]) => {
        if (active) {
          setResponse({
            username,
            mode,
            stats: data,
            error: "",
          });
        }
      })
      .catch((e) => {
        if (active) {
          setResponse({
            username,
            mode,
            stats: [],
            error: String(e),
          });
        }
      });

    return () => {
      active = false;
    };
  }, [username, mode]);

  const sum = (
    field: Exclude<keyof CategoryStats, "category" | "bestStreak">,
  ) => stats.reduce((total, s) => total + s[field], 0);

  const knownStreaks = stats
    .map((s) => s.bestStreak)
    .filter((value): value is number => typeof value === "number");

  const bestStreak = knownStreaks.length > 0 ? Math.max(...knownStreaks) : null;

  const totalQuestions = sum("totalQuestions");

  const accuracy =
    totalQuestions > 0
      ? Math.round((sum("correctAnswers") / totalQuestions) * 100)
      : 0;

  const averageAnswerTime =
    totalQuestions > 0 ? sum("totalAnswerTimeSeconds") / totalQuestions : 0;

  return (
    <div className="user-page">
      <h1>Sveiki, {username}!</h1>

      <h2>Statistika</h2>

      <label>
        Žaidimo režimas:{" "}
        <select
          value={mode}
          onChange={(e) => setMode(e.target.value as GameMode)}
        >
          <option value="all">Visi žaidimai</option>
          <option value="single">Singleplayer</option>
          <option value="multi">Multiplayer</option>
        </select>
      </label>

      {mode === "multi" && (
        <div className="user-page-summary">
          {outcomeError ? (
            <p>{outcomeError}</p>
          ) : outcomes?.username === username ? (
            <p>
              🏆 Laimėta: {outcomes.wins} · Pralaimėta: {outcomes.losses}
            </p>
          ) : (
            <p>Krauname pergalių statistiką...</p>
          )}
        </div>
      )}

      {!loading && !error && stats.length > 0 && (
        <div className="user-page-summary">
          <p>Teisingai atsakyta: {accuracy}%</p>
          <p>Vidutinis atsakymo laikas: {averageAnswerTime.toFixed(1)} s</p>
          <p>🔥 Daugiausia teisingų atsakymų iš eilės: {bestStreak ?? "—"}</p>
        </div>
      )}

      {loading ? (
        <p>Kraunama statistika...</p>
      ) : error ? (
        <p>{error}</p>
      ) : stats.length === 0 ? (
        <p className="user-page-empty">Šiame režime dar nėra žaidimų.</p>
      ) : (
        <table className="stats-table">
          <thead>
            <tr>
              <th>Kategorija</th>
              <th>Taškai</th>
              <th>Žaidimai</th>
              <th>Teisingi atsakymai</th>
              <th>Teisingai (%)</th>
              <th>🔥 Daugiausia teisingų iš eilės</th>
            </tr>
          </thead>

          <tbody>
            {stats.map((s) => (
              <tr key={s.category}>
                <td>{s.category}</td>
                <td>{s.totalScore}</td>
                <td>{s.gamesPlayed}</td>
                <td>
                  {s.correctAnswers} / {s.totalQuestions}
                </td>
                <td>
                  {s.totalQuestions > 0
                    ? Math.round((s.correctAnswers / s.totalQuestions) * 100)
                    : 0}
                  %
                </td>
                <td>{s.bestStreak ?? "—"}</td>
              </tr>
            ))}
          </tbody>

          <tfoot>
            <tr>
              <th>Iš viso</th>
              <th>{sum("totalScore")}</th>
              <th>{sum("gamesPlayed")}</th>
              <th>
                {sum("correctAnswers")} / {totalQuestions}
              </th>
              <th>{accuracy}%</th>
              <th>{bestStreak ?? "—"}</th>
            </tr>
          </tfoot>
        </table>
      )}

      <div className="user-page-buttons">
        <button className="back-button" onClick={onBack}>
          Atgal
        </button>
        <button onClick={onLogout}>Atsijungti</button>
      </div>
    </div>
  );
}

export default UserPage;
