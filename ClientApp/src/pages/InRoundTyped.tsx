import {
  prepareMultiplayerRound,
  completeMultiplayerRound,
} from "../games/multiplayerRounds";
import { useCallback, useEffect, useRef, useState } from "react";
import type { FormEvent } from "react";

// A round where the player types the answer instead of picking an option.
// It works with any game whose API has the same shape as /api/mathquestions.

type Session = { sessionId: string; playerId: string };
type Question = {
  questionId: string;
  questionNumber: number;
  totalQuestions: number;
  text: string;
  timeLimitSeconds: number;
};
type Answer = {
  isCorrect: boolean;
  correctAnswer: number;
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

export default function InRoundTyped({
  apiPath,
  questionCount,
  questionTypes,
  seed,
  isMultiplayer = false,
  roomCode,
  onAbort,
  onFinished,
  onBack,
}: {
  apiPath: string;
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
  const [result, setResult] = useState<Result | null>(null);
  const [text, setText] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [deadline, setDeadline] = useState(0);
  const [now, setNow] = useState(() => Date.now());
  const [streak, setStreak] = useState(0);
  const inputRef = useRef<HTMLInputElement>(null);
  const timeoutSent = useRef<string | null>(null);

  // Re-render four times a second while a question is waiting for an answer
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

  // Put the cursor in the input whenever a new question is ready
  useEffect(() => {
    if (question && !answer && !busy) inputRef.current?.focus();
  }, [question, answer, busy]);

  useEffect(() => {
    let active = true;

    async function start() {
      try {
        const s = await api<Session>(`${apiPath}/session`, {
          questionCount,
          questionTypes,
          seed,
          isMultiplayer,
        });
        if (!active) return;
        const q = await api<Question>(
          `${apiPath}/session/${s.sessionId}/questions`,
          {},
        );
        if (!active) return;
        const sharedDeadline = await prepareMultiplayerRound(
          roomCode,
          seed,
          s,
          q,
        );
        if (active) {
          setSession(s);
          setStreak(0);
          setQuestion(q);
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
  }, [apiPath, questionCount, questionTypes, seed, isMultiplayer, roomCode]);

  const submitAnswer = useCallback(
    async (skip = false) => {
      if (!session || !question || answer || busy || (!skip && !text.trim()))
        return;
      setBusy(true);
      setError("");
      try {
        const checked = await api<Answer>(
          `${apiPath}/session/${session.sessionId}/answer`,
          {
            questionId: question.questionId,
            playerId: session.playerId,
            answer: skip ? null : text,
            skip,
          },
        );

        setAnswer(checked);
        setStreak(checked.currentStreak);
      } catch (e) {
        setError(String(e));
      } finally {
        setBusy(false);
      }
    },
    [session, question, answer, busy, text, apiPath],
  );

  function submit(event: FormEvent) {
    event.preventDefault();
    if (secondsLeft > 0) void submitAnswer();
  }

  useEffect(() => {
    if (!question || answer || busy || deadline === 0 || secondsLeft > 0)
      return;
    if (timeoutSent.current === question.questionId) return;
    timeoutSent.current = question.questionId;
    void submitAnswer(true);
  }, [question, answer, busy, deadline, secondsLeft, submitAnswer]);

  const next = useCallback(async () => {
    if (!session || !question || !answer || busy) return;
    setBusy(true);
    setError("");
    try {
      await completeMultiplayerRound(roomCode, seed, question.questionNumber);
      const url = `${apiPath}/session/${session.sessionId}`;

      if (question.questionNumber === question.totalQuestions) {
        const finalResult = await api<Result>(
          `${url}/result?playerId=${session.playerId}`,
        );
        setResult(finalResult);
        if (roomCode) onFinished?.(finalResult.saved);
      } else {
        const q = await api<Question>(`${url}/questions`, {});
        const sharedDeadline = await prepareMultiplayerRound(
          roomCode,
          seed,
          session,
          q,
        );
        setQuestion(q);
        startTimer(sharedDeadline);
        setText("");
        setAnswer(null);
      }
    } catch (e) {
      setError(String(e));
    } finally {
      setBusy(false);
    }
  }, [session, question, answer, busy, roomCode, seed, apiPath, onFinished]);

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
          <h2 className="geo-question-text math-question-text">
            {question.text}
          </h2>

          {streak >= 3 && <p>🔥 {streak} teisingi atsakymai iš eilės!</p>}
        <form className="math-answer-form" onSubmit={submit}>
            <input
              ref={inputRef}
              className="math-answer-input"
              type="text"
              value={text}
              onChange={(e) => setText(e.target.value)}
              disabled={!!answer || busy || secondsLeft === 0}
              pattern="-?[0-9]+"
              title="Įrašyk sveikąjį skaičių"
              placeholder="Tavo atsakymas"
              autoComplete="off"
            />
            <button
              className="start-game-button"
              type="submit"
              disabled={!!answer || busy || secondsLeft === 0 || !text.trim()}
            >
              Atsakyti
            </button>
          </form>

          {!answer && secondsLeft === 0 && error && (
            <div className="acc-actions">
              <button
                className="start-game-button"
                disabled={busy}
                onClick={() => void submitAnswer(true)}
              >
                Bandyti dar kartą
              </button>
            </div>
          )}

          {answer && (
            <div className="geo-feedback">
              <p
                className={
                  answer.isCorrect ? "geo-status-correct" : "geo-status-wrong"
                }
              >
                {answer.isCorrect
                  ? `Teisingai! (+${answer.pointsEarned} tšk.)`
                  : `Neteisingai! Teisingas atsakymas: ${answer.correctAnswer}`}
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
