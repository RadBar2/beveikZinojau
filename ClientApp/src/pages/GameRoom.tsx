import { useCallback, useEffect, useRef, useState } from "react";
import connection from "../signalR";
import "./MultiplayerLeaderboard.css";
import AccentuationRound from "./AccentuationRound";
import HistoryInRound from "./HistoryInRound";
import InRound from "./InRound";
import InRoundTyped from "./InRoundTyped";
import {
  historyDifficulties,
  historyPeriods,
  historyScopes,
} from "../games/historySettings";

type Scoreboard = {
  seed: number;
  revision: number;
  questionCount: number;
  finished: boolean;
  outcomesSaved: boolean;
  players: {
    username: string;
    points: number;
    answered: number;
    correct: number;
    bestStreak: number;
    left: boolean;
    winner: boolean;
  }[];
};

const questionTypes = {
  capital: "Sostinės",
  flag: "Vėliavos",
  map: "Žemėlapiai",
  outline: "Kontūrai",
  neighbour: "Kaimyninės šalys",
};

const mathOperations = {
  add: "Sudėtis",
  sub: "Atimtis",
  mul: "Daugyba",
  div: "Dalyba",
};

const accentuationLevels = [
  { level: 1, label: "I lygis" },
  { level: 2, label: "II lygis" },
  { level: 3, label: "III lygis" },
  { level: 4, label: "IV lygis" },
  { level: 5, label: "V lygis" },
];

function GameRoom({
  category,
  roomCode,
  players,
  isHost,
  onLeave,
}: {
  category: string;
  roomCode: string | null;
  players: string[];
  isHost: boolean;
  onLeave: () => void;
}) {
  const [playing, setPlaying] = useState(false);
  const [questionCount, setQuestionCount] = useState(5);
  const [selectedTypes, setSelectedTypes] = useState(
    Object.keys(questionTypes),
  );
  const [selectedOperations, setSelectedOperations] = useState(
    Object.keys(mathOperations),
  );
  const [selectedLevels, setSelectedLevels] = useState<number[]>([1]);
  const [historyScope, setHistoryScope] = useState("All");
  const [historyPeriod, setHistoryPeriod] = useState("All");
  const [historyDifficulty, setHistoryDifficulty] = useState(1);
  const [seed, setSeed] = useState<number | null>(null);
  const [roomError, setRoomError] = useState("");
  const [scoreboard, setScoreboard] = useState<Scoreboard | null>(null);
  const activeSeed = useRef<number | null>(null);
  const [personalResultSaved, setPersonalResultSaved] = useState<
    boolean | null
  >(null);
  const [scoreboardError, setScoreboardError] = useState("");
  const [leaderboardExpanded, setLeaderboardExpanded] = useState(false);

  const acceptScoreboard = useCallback((board: Scoreboard) => {
    if (activeSeed.current !== board.seed) return;
    setScoreboard((previous) =>
      previous?.seed === board.seed && previous.revision > board.revision
        ? previous
        : board,
    );
    setScoreboardError("");
  }, []);

  const refreshScoreboard = useCallback(async () => {
    if (!roomCode || seed === null || activeSeed.current !== seed) return;
    try {
      const board = await connection.invoke<Scoreboard>(
        "GetScoreboard",
        roomCode,
        seed,
      );
      acceptScoreboard(board);
    } catch (error) {
      if (activeSeed.current === seed) setScoreboardError(String(error));
    }
  }, [roomCode, seed, acceptScoreboard]);

  const handleRoundFinished = useCallback(
    (saved: boolean) => {
      if (!roomCode || seed === null || activeSeed.current !== seed) return;
      setPersonalResultSaved(saved);
      void refreshScoreboard();
    },
    [roomCode, seed, refreshScoreboard],
  );

  useEffect(() => {
    const handleGameStarted = (
      count: number,
      types: string[],
      levels: number[],
      gameSeed: number,
    ) => {
      activeSeed.current = gameSeed;
      setScoreboard(null);
      setLeaderboardExpanded(false);
      setPersonalResultSaved(null);
      setScoreboardError("");
      setRoomError("");
      setQuestionCount(count);
      setSelectedTypes(types);
      setSelectedOperations(types);
      setSelectedLevels(levels);
      setHistoryScope(types[0] ?? "All");
      setHistoryPeriod(types[1] ?? "All");
      setHistoryDifficulty(levels[0] ?? 1);
      setSeed(gameSeed);
      setPlaying(true);
    };

    const handleCancelled = (message: string, cancelledSeed: number) => {
      if (activeSeed.current !== cancelledSeed) return;
      activeSeed.current = null;
      setPlaying(false);
      setRoomError(message);
    };
    connection.on("ScoreboardUpdated", acceptScoreboard);
    connection.on("GameStarted", handleGameStarted);
    connection.on("GameCancelled", handleCancelled);

    return () => {
      connection.off("ScoreboardUpdated", acceptScoreboard);
      connection.off("GameStarted", handleGameStarted);
      connection.off("GameCancelled", handleCancelled);
    };
  }, [acceptScoreboard]);

  async function handleStartClick() {
    if (roomCode) {
      const types =
        category === "Matematika"
          ? selectedOperations
          : category === "Geografija"
            ? selectedTypes
            : category === "Istorija"
              ? [historyScope, historyPeriod]
              : [];
      const levels =
        category === "Istorija" ? [historyDifficulty] : selectedLevels;
      try {
        await connection.invoke(
          "StartGame",
          roomCode,
          questionCount,
          types,
          levels,
        );
      } catch (error) {
        setRoomError(String(error));
      }
    } else {
      setPlaying(true);
    }
  }

  function renderRound() {
    if (category === "Lietuvių kalba") {
      return (
        <AccentuationRound
          questionCount={questionCount}
          levels={selectedLevels}
          seed={seed}
          key={seed ?? "solo"}
          roomCode={roomCode}
          onAbort={onLeave}
          onFinished={handleRoundFinished}
          isMultiplayer={roomCode !== null}
          onBack={() => setPlaying(false)}
        />
      );
    }

    if (category === "Matematika") {
      return (
        <InRoundTyped
          apiPath="/api/mathquestions"
          questionCount={questionCount}
          questionTypes={selectedOperations}
          seed={seed}
          key={seed ?? "solo"}
          roomCode={roomCode}
          onAbort={onLeave}
          onFinished={handleRoundFinished}
          isMultiplayer={roomCode !== null}
          onBack={() => setPlaying(false)}
        />
      );
    }

    if (category === "Istorija") {
      return (
        <HistoryInRound
          questionCount={questionCount}
          scope={historyScope}
          period={historyPeriod}
          difficulty={historyDifficulty}
          seed={seed}
          key={seed ?? "solo"}
          roomCode={roomCode}
          onAbort={onLeave}
          onFinished={handleRoundFinished}
          isMultiplayer={roomCode !== null}
          onBack={() => setPlaying(false)}
        />
      );
    }

    return (
      <InRound
        questionCount={questionCount}
        questionTypes={selectedTypes}
        seed={seed}
        key={seed ?? "solo"}
        roomCode={roomCode}
        onAbort={onLeave}
        onFinished={handleRoundFinished}
        isMultiplayer={roomCode !== null}
        onBack={() => setPlaying(false)}
      />
    );
  }

  function getPlace(board: Scoreboard, player: Scoreboard["players"][number]) {
    if (player.left) return "—";
    return String(
      1 +
        board.players.filter(
          (other) => !other.left && other.points > player.points,
        ).length,
    );
  }

  function getPlayerStatus(
    board: Scoreboard,
    player: Scoreboard["players"][number],
  ) {
    if (player.left) return "Išėjo";
    if (player.winner) return "Nugalėtojas";
    return board.finished ? "Baigė" : "Žaidžia";
  }

  function renderLiveLeaderboard(board: Scoreboard) {
    return (
      <ol className="mp-leaderboard-list" aria-label="Žaidėjų taškai">
        {board.players.map((player) => (
          <li className="mp-leaderboard-row" key={player.username}>
            <span className="mp-leaderboard-place">
              {getPlace(board, player)}
              {player.left ? "" : "."}
            </span>
            <span className="mp-leaderboard-name">
              {player.username}
              {player.left && <small className="mp-player-status">Išėjo</small>}
            </span>
            <strong className="mp-leaderboard-points">{player.points}</strong>
          </li>
        ))}
      </ol>
    );
  }

  function renderFinalScoreboard(board: Scoreboard) {
    const winners = board.players.filter((player) => player.winner);
    return (
      <>
        {winners.length > 0 && (
          <div className="mp-winner-summary">
            <p>{winners.length === 1 ? "Nugalėtojas" : "Nugalėtojai"}</p>
            <strong>
              {winners.map((player) => player.username).join(", ")}
            </strong>
            <p>{winners[0].points} tašk.</p>
          </div>
        )}
        <table className="stats-table mp-final-table">
          <thead>
            <tr>
              <th scope="col">Vieta</th>
              <th scope="col">Žaidėjas</th>
              <th scope="col">Taškai</th>
              <th scope="col">Atsakyta</th>
              <th scope="col">Teisingai</th>
              <th scope="col">🔥 Daugiausia teisingų iš eilės</th>
            </tr>
          </thead>
          <tbody>
            {board.players.map((player) => (
              <tr key={player.username}>
                <td>{getPlace(board, player)}</td>
                <td>
                  <strong>{player.username}</strong>
                  <small className="mp-player-status">
                    {getPlayerStatus(board, player)}
                  </small>
                </td>
                <td>{player.points}</td>
                <td>
                  {player.answered}/{board.questionCount}
                </td>
                <td>
                  {player.correct}/{board.questionCount}
                </td>
                <td>{player.bestStreak}</td>
              </tr>
            ))}
          </tbody>
        </table>
        <ul className="mp-final-cards" aria-label="Žaidėjų rezultatai">
          {board.players.map((player) => (
            <li className="mp-final-player" key={player.username}>
              <div className="mp-final-player-heading">
                <span>
                  {getPlace(board, player)}
                  {player.left ? "" : "."}
                </span>
                <strong>{player.username}</strong>
                <small className="mp-player-status">
                  {getPlayerStatus(board, player)}
                </small>
              </div>
              <dl className="mp-final-player-stats">
                <div>
                  <dt>Taškai</dt>
                  <dd>{player.points}</dd>
                </div>
                <div>
                  <dt>Atsakyta</dt>
                  <dd>
                    {player.answered}/{board.questionCount}
                  </dd>
                </div>
                <div>
                  <dt>Teisingai</dt>
                  <dd>
                    {player.correct}/{board.questionCount}
                  </dd>
                </div>
                <div>
                  <dt>🔥 Daugiausia teisingų iš eilės</dt>
                  <dd>{player.bestStreak}</dd>
                </div>
              </dl>
            </li>
          ))}
        </ul>
      </>
    );
  }

  // Do not unmount the round until its individual result API request finishes.
  if (playing && roomCode && personalResultSaved !== null) {
    return (
      <main className="acc-game-container">
        <div className="acc-card mp-results-card">
          <h2>
            {scoreboard?.finished ? "Žaidimas baigtas!" : "Žaidimo rezultatai"}
          </h2>
          {scoreboard?.finished ? (
            <>
              <p>
                {category} · {scoreboard.questionCount} klausimų
              </p>
              {renderFinalScoreboard(scoreboard)}
              {!scoreboard.outcomesSaved && (
                <div>
                  <p>Nepavyko išsaugoti pergalių statistikos.</p>
                  <button
                    className="acc-back-btn"
                    onClick={() => void refreshScoreboard()}
                  >
                    Bandyti dar kartą
                  </button>
                </div>
              )}
              <p>
                {personalResultSaved
                  ? "Rezultatas išsaugotas tavo profilyje."
                  : "Nepavyko išsaugoti rezultato profilyje."}
              </p>
            </>
          ) : (
            <>
              <p>Ruošiame bendrus rezultatus...</p>
              {scoreboardError && (
                <p className="acc-error">{scoreboardError}</p>
              )}
              <button
                className="acc-back-btn"
                onClick={() => void refreshScoreboard()}
              >
                Atnaujinti rezultatus
              </button>
            </>
          )}
          <div className="acc-room-buttons mp-results-buttons">
            <button className="acc-back-btn" onClick={onLeave}>
              Išeiti iš kambario
            </button>
            <button
              className="start-game-button"
              onClick={() => setPlaying(false)}
            >
              Grįžti į kambarį
            </button>
          </div>
        </div>
      </main>
    );
  }

  if (playing) {
    if (!roomCode) return renderRound();
    return (
      <div className="mp-round-layout">
        <div className="mp-round-content">{renderRound()}</div>
        <aside className="mp-leaderboard">
          <h2 className="mp-leaderboard-heading">Lyderiai</h2>
          <button
            type="button"
            className="mp-leaderboard-toggle"
            aria-expanded={leaderboardExpanded}
            aria-controls="mp-live-leaderboard"
            onClick={() => setLeaderboardExpanded((value) => !value)}
          >
            Lyderiai {scoreboard ? `(${scoreboard.players.length})` : ""}
            <span aria-hidden="true">{leaderboardExpanded ? "▴" : "▾"}</span>
          </button>
          <div
            id="mp-live-leaderboard"
            className={`mp-leaderboard-body${leaderboardExpanded ? " is-expanded" : ""}`}
          >
            {scoreboard ? (
              renderLiveLeaderboard(scoreboard)
            ) : (
              <p>Krauname taškus...</p>
            )}
          </div>
        </aside>
      </div>
    );
  }

  const isValidQuestionCount =
    Number.isInteger(questionCount) &&
    questionCount >= 1 &&
    (category !== "Istorija" || questionCount <= 20);
  const canStart =
    isValidQuestionCount &&
    ((category === "Geografija" && selectedTypes.length > 0) ||
      (category === "Matematika" && selectedOperations.length > 0) ||
      (category === "Lietuvių kalba" && selectedLevels.length > 0) ||
      category === "Istorija");

  return (
    <main className="game-room">
      <h2>{category}</h2>
      {roomError && <p className="acc-error">{roomError}</p>}

      {roomCode && (
        <>
          <div className="room-code">
            <p>Kambario kodas</p>
            <h1>{roomCode}</h1>
          </div>

          <div className="room-players">
            <h2>Žaidėjai</h2>
            {players.map((player) => (
              <div className="player" key={player}>
                {player}
              </div>
            ))}
          </div>
          <audio src="/sounds/waiting.mp3" autoPlay loop />
        </>
      )}

      {isHost ? (
        <>
          {(category === "Geografija" ||
            category === "Matematika" ||
            category === "Lietuvių kalba" ||
            category === "Istorija") && (
            <div className="acc-room-settings">
              <p>
                {category === "Lietuvių kalba"
                  ? "Žodžių skaičius:"
                  : "Klausimų skaičius:"}
              </p>
              <input
                type="number"
                min={1}
                max={
                  category === "Lietuvių kalba"
                    ? 50
                    : category === "Istorija"
                      ? 20
                      : undefined
                }
                value={questionCount}
                onChange={(event) =>
                  setQuestionCount(Number(event.target.value))
                }
              />
            </div>
          )}

          {category === "Geografija" && (
            <div className="acc-room-settings">
              <p>Kokie klausimai?</p>
              <div className="acc-level-checkboxes">
                {Object.entries(questionTypes).map(([type, label]) => (
                  <label key={type} className="acc-level-label">
                    <input
                      type="checkbox"
                      checked={selectedTypes.includes(type)}
                      onChange={() =>
                        setSelectedTypes((current) =>
                          current.includes(type)
                            ? current.filter((item) => item !== type)
                            : [...current, type],
                        )
                      }
                    />
                    {label}
                  </label>
                ))}
              </div>
            </div>
          )}

          {category === "Matematika" && (
            <div className="acc-room-settings">
              <p>Veiksmai:</p>
              <div className="acc-level-checkboxes">
                {Object.entries(mathOperations).map(([type, label]) => (
                  <label key={type} className="acc-level-label">
                    <input
                      type="checkbox"
                      checked={selectedOperations.includes(type)}
                      onChange={() =>
                        setSelectedOperations((current) =>
                          current.includes(type)
                            ? current.filter((item) => item !== type)
                            : [...current, type],
                        )
                      }
                    />
                    {label}
                  </label>
                ))}
              </div>
            </div>
          )}

          {category === "Lietuvių kalba" && (
            <div className="acc-room-settings">
              <p>Pasirink lygius:</p>
              <div className="acc-level-checkboxes">
                {accentuationLevels.map(({ level, label }) => (
                  <label key={level} className="acc-level-label">
                    <input
                      type="checkbox"
                      checked={selectedLevels.includes(level)}
                      onChange={() =>
                        setSelectedLevels((current) =>
                          current.includes(level)
                            ? current.filter((item) => item !== level)
                            : [...current, level],
                        )
                      }
                    />
                    {label}
                  </label>
                ))}
              </div>
            </div>
          )}

          {category === "Istorija" && (
            <>
              <label className="history-setting">
                Sritis:
                <select
                  value={historyScope}
                  onChange={(event) => setHistoryScope(event.target.value)}
                >
                  {historyScopes.map(({ value, label }) => (
                    <option key={value} value={value}>
                      {label}
                    </option>
                  ))}
                </select>
              </label>

              <label className="history-setting">
                Laikotarpis:
                <select
                  value={historyPeriod}
                  onChange={(event) => setHistoryPeriod(event.target.value)}
                >
                  {historyPeriods.map(({ value, label }) => (
                    <option key={value} value={value}>
                      {label}
                    </option>
                  ))}
                </select>
              </label>

              <label className="history-setting">
                Sudėtingumas:
                <select
                  value={historyDifficulty}
                  onChange={(event) =>
                    setHistoryDifficulty(Number(event.target.value))
                  }
                >
                  {historyDifficulties.map(({ value, label }) => (
                    <option key={value} value={value}>
                      {label}
                    </option>
                  ))}
                </select>
              </label>
            </>
          )}
        </>
      ) : (
        <p className="acc-instruction">
          Palauk, kol kambario šeimininkas pradės žaidimą.
        </p>
      )}

      <div className="acc-room-buttons">
        <button className="acc-back-btn" onClick={onLeave}>
          {roomCode ? "Išeiti iš kambario" : "Grįžti į pradžią"}
        </button>
        {isHost && (
          <button
            className="start-game-button"
            disabled={!canStart}
            onClick={handleStartClick}
          >
            Pradėti žaidimą
          </button>
        )}
      </div>
    </main>
  );
}

export default GameRoom;
