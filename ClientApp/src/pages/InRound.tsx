import {
  prepareMultiplayerRound,
  completeMultiplayerRound,
} from "../games/multiplayerRounds";
import { useCallback, useEffect, useRef, useState } from "react";

type Session = { sessionId: string; playerId: string };
type Question = {
  questionId: string;
  questionNumber: number;
  totalQuestions: number;
  text: string;
  imageUrl: string | null;
  options: string[];
  timeLimitSeconds: number;
};
type Answer = {
  isCorrect: boolean;
  correctOptionIndex: number;
  pointsEarned: number;
  totalPoints: number;
  currentStreak: number;
  bestStreak: number;
};
type Result = {
  correctAnswers: number;
  totalQuestions: number;
  totalPoints: number;
  saved: boolean;
  bestStreak: number;
};

async function api<T>(url: string, data?: object): Promise<T> {
  const response = await fetch(
    url,
    data
      ? {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify(data),
        }
      : undefined,
  );

  if (!response.ok) throw new Error(await response.text());
  return response.json();
}

export default function InRound({
  questionCount,
  questionTypes,
  seed,
  isMultiplayer = false,
  roomCode,
  onAbort,
  onFinished,
  onBack,
}: {
  questionCount: number;
  questionTypes: string[];
  seed?: number | null;
  isMultiplayer?: boolean;
  roomCode?: string | null;
  onAbort?: () => void;
  onFinished?: (saved: boolean) => void;
  onBack: () => void;
}) {
  const [session, setSession] = useState<Session | null>(null);
  const [question, setQuestion] = useState<Question | null>(null);
  const [answer, setAnswer] = useState<Answer | null>(null);
  const [selectedOption, setSelectedOption] = useState<number | null>(null);
  const [result, setResult] = useState<Result | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [deadline, setDeadline] = useState(0);
  const [now, setNow] = useState(() => Date.now());
  const timeoutSent = useRef<string | null>(null);
  const [streak, setStreak] = useState(0);
  const [answerStatus, setAnswerStatus] = useState<
    "normal" | "skipped" | "timeout"
  >("normal");

  useEffect(() => {
    if (!question || answer) return;
    const id = setInterval(() => setNow(Date.now()), 250);
    return () => clearInterval(id);
  }, [question, answer]);

  function startTimer(sharedDeadline: number) {
    setNow(Date.now());
    setDeadline(sharedDeadline);
  }

  const secondsLeft = Math.max(0, Math.ceil((deadline - now) / 1000));

  useEffect(() => {
    let active = true;

    async function start() {
      try {
        const newSession = await api<Session>("/api/geoquestions/session", {
          questionCount,
          questionTypes,
          seed,
          isMultiplayer,
        });
        if (!active) return;
        const firstQuestion = await api<Question>(
          `/api/geoquestions/session/${newSession.sessionId}/questions`,
          {},
        );
        if (!active) return;
        const sharedDeadline = await prepareMultiplayerRound(
          roomCode,
          seed,
          newSession,
          firstQuestion,
        );
        if (active) {
          setSession(newSession);
          setStreak(0);
          setQuestion(firstQuestion);
          startTimer(sharedDeadline);
        }
      } catch (e) {
        if (active) setError(String(e));
      }
    }

    void start();
    return () => {
      active = false;
    };
  }, [questionCount, questionTypes, seed, isMultiplayer, roomCode]);

  const choose = useCallback(
    async (index: number | null) => {
      if (!session || !question || answer || busy) return;

      setBusy(true);
      setError("");

      try {
        const checked = await api<Answer>(
          `/api/geoquestions/session/${session.sessionId}/answer`,
          {
            questionId: question.questionId,
            playerId: session.playerId,
            selectedOptionIndex: index,
          },
        );

        setSelectedOption(index);
        setAnswer(checked);
        setAnswerStatus(
          index === null
            ? secondsLeft === 0
              ? "timeout"
              : "skipped"
            : "normal",
        );

        setStreak(checked.currentStreak);
      } catch (e) {
        setError(String(e));
      } finally {
        setBusy(false);
      }
    },
    [session, question, answer, busy, secondsLeft],
  );

  useEffect(() => {
    if (!session || !question || answer || busy) return;
    if (deadline === 0 || secondsLeft > 0) return;
    if (timeoutSent.current === question.questionId) return;

    timeoutSent.current = question.questionId;
    void choose(null);
  }, [session, question, answer, busy, deadline, secondsLeft, choose]);

  const next = useCallback(async () => {
    if (!session || !question || !answer || busy) return;
    setBusy(true);
    setError("");
    try {
      await completeMultiplayerRound(roomCode, seed, question.questionNumber);
      const url = `/api/geoquestions/session/${session.sessionId}`;

      if (question.questionNumber === question.totalQuestions) {
        const finalResult = await api<Result>(
          `${url}/result?playerId=${session.playerId}`,
        );
        setResult(finalResult);
        if (roomCode) onFinished?.(finalResult.saved);
      } else {
        const nextQuestion = await api<Question>(`${url}/questions`, {});
        const sharedDeadline = await prepareMultiplayerRound(
          roomCode,
          seed,
          session,
          nextQuestion,
        );
        setQuestion(nextQuestion);
        setAnswer(null);
        setSelectedOption(null);
        setAnswerStatus("normal");
        startTimer(sharedDeadline);
      }
    } catch (e) {
      setError(String(e));
    } finally {
      setBusy(false);
    }
  }, [session, question, answer, busy, roomCode, seed, onFinished]);

  const autoAdvanced = useRef<string | null>(null);
  useEffect(() => {
    if (!roomCode || !question || !answer || busy || result) return;
    if (autoAdvanced.current === question.questionId) return;
    const timer = setTimeout(() => {
      autoAdvanced.current = question.questionId;
      void next();
    }, 50);
    return () => clearTimeout(timer);
  }, [roomCode, question, answer, busy, result, next]);

  function getOptionClass(index: number): string {
    const classes = ["geo-option-btn"];
    if (!answer) return classes.join(" ");

    if (index === answer.correctOptionIndex) {
      classes.push("geo-option-correct");
    } else if (index === selectedOption && !answer.isCorrect) {
      classes.push("geo-option-incorrect");
    }
    return classes.join(" ");
  }

  return (
    <main className="acc-game-container">
      <div className="acc-top-bar">
        <button
          className="acc-back-btn"
          onClick={roomCode && !result ? (onAbort ?? onBack) : onBack}
        >
          {roomCode && !result ? "← Išeiti iš žaidimo" : "← Grįžti į kambarį"}
        </button>
        {question && !result && (
          <div className="acc-stats-bar">
            <span>
              Klausimas: {question.questionNumber}/{question.totalQuestions}
            </span>
            <span>Laikas: {secondsLeft} s</span>
            {answer && <span>Taškai: {answer.totalPoints}</span>}
          </div>
        )}
      </div>

      {error && <p className="acc-error">Klaida: {error}</p>}

      {result ? (
        <div className="acc-card">
          <h2>Žaidimas baigtas!</h2>
          <p className="acc-result-score">
            Teisingai:{" "}
            <strong>
              {result.correctAnswers} / {result.totalQuestions}
            </strong>
          </p>
          <h3 className="acc-result-points">
            Iš viso taškų: {result.totalPoints}
          </h3>
          <p>🔥 Daugiausia teisingų atsakymų iš eilės: {result.bestStreak}</p>
          <p>
            {result.saved
              ? "Rezultatas išsaugotas tavo profilyje."
              : "Prisijunk, kad rezultatas būtų išsaugotas."}
          </p>
          <button className="start-game-button" onClick={onBack}>
            Žaisti dar kartą
          </button>
        </div>
      ) : question ? (
        <div className="acc-card">
          <h2 className="geo-question-text">{question.text}</h2>

          {question.imageUrl && (
            <div className="geo-image-wrapper">
              <img
                src={question.imageUrl}
                alt="Klausimas"
                className="geo-question-image"
              />
            </div>
          )}

          {streak >= 3 && <p>🔥 {streak} teisingi atsakymai iš eilės!</p>}
          <div className="geo-options-grid">
            {question.options.map((option, index) => (
              <button
                key={index}
                className={getOptionClass(index)}
                disabled={!!answer || busy || secondsLeft === 0}
                onClick={() => void choose(index)}
              >
                {option}
              </button>
            ))}
          </div>

          {!answer && secondsLeft > 0 && (
            <div style={{ marginTop: "24px" }}>
              <button disabled={busy} onClick={() => void choose(null)}>
                Praleisti klausimą
              </button>
            </div>
          )}

          {!answer && secondsLeft === 0 && error && (
            <button disabled={busy} onClick={() => void choose(null)}>
              Bandyti dar kartą
            </button>
          )}

          {answer && (
            <div className="geo-feedback">
              <p
                className={
                  answer.isCorrect ? "geo-status-correct" : "geo-status-wrong"
                }
              >
                {answerStatus === "timeout"
                  ? "Laikas baigėsi!"
                  : answerStatus === "skipped"
                    ? "Klausimas praleistas!"
                    : answer.isCorrect
                      ? `Teisingai! (+${answer.pointsEarned} tšk.)`
                      : `Neteisingai! Teisingas atsakymas: ${question.options[answer.correctOptionIndex]}`}
              </p>
              {roomCode && !error ? (
                <p>Palauk, kol kiti atsakys...</p>
              ) : (
                <button
                  className="start-game-button"
                  disabled={busy}
                  onClick={next}
                >
                  {question.questionNumber === question.totalQuestions
                    ? "Rezultatai"
                    : "Kitas klausimas"}
                </button>
              )}
            </div>
          )}
        </div>
      ) : (
        <p>Kraunama...</p>
      )}
    </main>
  );
}
