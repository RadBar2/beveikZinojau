import {
  prepareMultiplayerRound,
  completeMultiplayerRound,
} from "../games/multiplayerRounds";
import { useCallback, useEffect, useRef, useState } from "react";

type Session = { sessionId: string; playerId: string };
type Card = { id: string; title: string };
type RevealedCard = Card & { displayDate: string; correctPosition: number };
type Question = {
  questionId: string;
  questionNumber: number;
  totalQuestions: number;
  timeLimitSeconds: number;
  cards: Card[];
};
type Answer = {
  isCorrect: boolean;
  correctTimeline: RevealedCard[];
  pointsEarned: number;
  totalPoints: number;
  currentStreak: number;
  bestStreak: number;
};
type Result = {
  totalQuestions: number;
  correctAnswers: number;
  wrongAnswers: number;
  accuracyPercent: number;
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

export default function HistoryInRound({
  questionCount,
  scope,
  period,
  difficulty,
  seed,
  isMultiplayer = false,
  roomCode,
  onAbort,
  onFinished,
  onBack,
}: {
  questionCount: number;
  scope: string;
  period: string;
  difficulty: number;
  seed?: number | null;
  isMultiplayer?: boolean;
  roomCode?: string | null;
  onAbort?: () => void;
  onFinished?: (saved: boolean) => void;
  onBack: () => void;
}) {
  const [session, setSession] = useState<Session | null>(null);
  const [question, setQuestion] = useState<Question | null>(null);
  const [orderedCards, setOrderedCards] = useState<Card[]>([]);
  const [answer, setAnswer] = useState<Answer | null>(null);
  const [result, setResult] = useState<Result | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [deadline, setDeadline] = useState(0);
  const [now, setNow] = useState(() => Date.now());
  const [streak, setStreak] = useState(0);
  const timeoutSent = useRef<string | null>(null);

  useEffect(() => {
    if (!question || answer) return;
    const timerId = setInterval(() => setNow(Date.now()), 250);
    return () => clearInterval(timerId);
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
        const createdSession = await api<Session>(
          "/api/historyquestions/session",
          {
            questionCount,
            scope,
            period,
            difficulty,
            seed,
            isMultiplayer,
          },
        );
        if (!active) return;
        const firstQuestion = await api<Question>(
          `/api/historyquestions/session/${createdSession.sessionId}/questions`,
          {},
        );
        if (!active) return;
        const sharedDeadline = await prepareMultiplayerRound(
          roomCode,
          seed,
          createdSession,
          firstQuestion,
        );
        if (active) {
          setSession(createdSession);
          setStreak(0);
          setQuestion(firstQuestion);
          setOrderedCards(firstQuestion.cards);
          startTimer(sharedDeadline);
        }
      } catch (caught) {
        if (active) setError(String(caught));
      }
    }

    void start();
    return () => {
      active = false;
    };
  }, [questionCount, scope, period, difficulty, seed, isMultiplayer, roomCode]);

  const submit = useCallback(
    async (skip = false) => {
      if (!session || !question || answer || busy) return;

      setBusy(true);
      setError("");
      try {
        const checked = await api<Answer>(
          `/api/historyquestions/session/${session.sessionId}/answer`,
          {
            questionId: question.questionId,
            playerId: session.playerId,
            orderedEventIds: skip ? [] : orderedCards.map((card) => card.id),
            skip,
          },
        );
        setAnswer(checked);
        setStreak(checked.currentStreak);
      } catch (caught) {
        setError(String(caught));
      } finally {
        setBusy(false);
      }
    },
    [session, question, answer, busy, orderedCards],
  );

  useEffect(() => {
    if (!question || answer || busy || deadline === 0 || secondsLeft > 0)
      return;
    if (timeoutSent.current === question.questionId) return;

    timeoutSent.current = question.questionId;
    void submit(true);
  }, [question, answer, busy, deadline, secondsLeft, submit]);

  function moveCard(index: number, direction: -1 | 1) {
    setOrderedCards((current) => {
      const destination = index + direction;
      if (destination < 0 || destination >= current.length) return current;

      const reordered = [...current];
      [reordered[index], reordered[destination]] = [
        reordered[destination],
        reordered[index],
      ];
      return reordered;
    });
  }

  const next = useCallback(async () => {
    if (!session || !question || !answer || busy) return;

    setBusy(true);
    setError("");
    try {
      await completeMultiplayerRound(roomCode, seed, question.questionNumber);
      const sessionUrl = `/api/historyquestions/session/${session.sessionId}`;
      if (question.questionNumber === question.totalQuestions) {
        const finalResult = await api<Result>(
          `${sessionUrl}/result?playerId=${session.playerId}`,
        );
        setResult(finalResult);
        if (roomCode) onFinished?.(finalResult.saved);
      } else {
        const nextQuestion = await api<Question>(`${sessionUrl}/questions`, {});
        const sharedDeadline = await prepareMultiplayerRound(
          roomCode,
          seed,
          session,
          nextQuestion,
        );
        setQuestion(nextQuestion);
        setOrderedCards(nextQuestion.cards);
        setAnswer(null);
        startTimer(sharedDeadline);
      }
    } catch (caught) {
      setError(String(caught));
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

  const correctIds = answer?.correctTimeline.map((card) => card.id);

  return (
    <main className="history-game">
      <button onClick={roomCode && !result ? (onAbort ?? onBack) : onBack}>
        {roomCode && !result ? "Išeiti iš žaidimo" : "Grįžti į nustatymus"}
      </button>

      {error && <p className="history-error">Klaida: {error}</p>}

      {result ? (
        <section className="history-result">
          <h2>
            Teisingai: {result.correctAnswers}/{result.totalQuestions}
          </h2>
          <p>Teisingai atsakyta: {result.accuracyPercent}%</p>
          <h3>Taškai: {result.totalPoints}</h3>
          <p>🔥 Daugiausia teisingų atsakymų iš eilės: {result.bestStreak}</p>
          <p>
            {result.saved
              ? "Rezultatas išsaugotas tavo profilyje."
              : "Prisijunk, kad rezultatas būtų išsaugotas."}
          </p>
          <button onClick={onBack}>Baigti</button>
        </section>
      ) : question ? (
        <section className="history-question">
          <h2>
            Istorijos laiko juosta: {question.questionNumber}/
            {question.totalQuestions}
          </h2>
          <p>
            Išdėstyk įvykius nuo seniausio iki naujausio. Liko {secondsLeft} s.
            {answer && ` Taškai: ${answer.totalPoints}`}
          </p>

          {streak >= 3 && <p>🔥 {streak} teisingi atsakymai iš eilės!</p>}

          <ol className="history-timeline">
            {orderedCards.map((card, index) => {
              const correctIndex = correctIds?.indexOf(card.id) ?? -1;
              const revealed = answer?.correctTimeline[correctIndex];

              return (
                <li
                  className={
                    answer
                      ? correctIndex === index
                        ? "history-card history-card-correct"
                        : "history-card history-card-wrong"
                      : "history-card"
                  }
                  key={card.id}
                >
                  <span className="history-card-number">{index + 1}</span>
                  <span className="history-card-title">{card.title}</span>
                  {revealed && (
                    <span className="history-card-date">
                      {revealed.displayDate}
                    </span>
                  )}
                  {!answer && (
                    <span className="history-card-controls">
                      <button
                        aria-label={`Perkelti „${card.title}“ aukščiau`}
                        disabled={busy || index === 0 || secondsLeft === 0}
                        onClick={() => moveCard(index, -1)}
                      >
                        ↑
                      </button>
                      <button
                        aria-label={`Perkelti „${card.title}“ žemiau`}
                        disabled={
                          busy ||
                          index === orderedCards.length - 1 ||
                          secondsLeft === 0
                        }
                        onClick={() => moveCard(index, 1)}
                      >
                        ↓
                      </button>
                    </span>
                  )}
                </li>
              );
            })}
          </ol>

          {answer ? (
            <>
              <p>{answer.isCorrect ? "Teisingai!" : "Neteisingai!"}</p>
              {roomCode && !error ? (
                <p>Palauk, kol kiti atsakys...</p>
              ) : (
                <button disabled={busy} onClick={() => void next()}>
                  {question.questionNumber === question.totalQuestions
                    ? "Rezultatai"
                    : "Toliau"}
                </button>
              )}
            </>
          ) : (
            <>
              <button
                disabled={busy || secondsLeft === 0}
                onClick={() => void submit()}
              >
                Atsakyti
              </button>
              {secondsLeft === 0 && error && (
                <button disabled={busy} onClick={() => void submit(true)}>
                  Atsakymas neišsiųstas - bandyti dar kartą
                </button>
              )}
            </>
          )}
        </section>
      ) : error ? (
        <button
          disabled={busy}
          onClick={roomCode ? (onAbort ?? onBack) : onBack}
        >
          {roomCode ? "Išeiti iš žaidimo" : "Grįžti į nustatymus"}
        </button>
      ) : (
        <p>Kraunama...</p>
      )}
    </main>
  );
}
