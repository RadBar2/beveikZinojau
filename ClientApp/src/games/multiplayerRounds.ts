import connection from "../signalR";

type Session = { sessionId: string; playerId: string };
type Question = {
  questionId: string;
  questionNumber: number;
  timeLimitSeconds: number;
};

// Translate the shared server clock into a local countdown. The backend still
// checks scoring against its own common start time.
export async function prepareMultiplayerRound(
  roomCode: string | null | undefined,
  seed: number | null | undefined,
  session: Session,
  question: Question,
): Promise<number> {
  if (!roomCode) return Date.now() + question.timeLimitSeconds * 1000;
  if (seed == null) throw new Error("Nėra multiplayer žaidimo seed.");
  const timing = await connection.invoke<{
    startsAtUnixMs: number;
    serverNowUnixMs: number;
  }>(
    "PrepareRound",
    roomCode,
    seed,
    question.questionNumber,
    session.sessionId,
    session.playerId,
    question.questionId,
  );
  return (
    Date.now() +
    timing.startsAtUnixMs -
    timing.serverNowUnixMs +
    question.timeLimitSeconds * 1000
  );
}

export async function completeMultiplayerRound(
  roomCode: string | null | undefined,
  seed: number | null | undefined,
  number: number,
): Promise<void> {
  if (!roomCode) return;
  if (seed == null) throw new Error("Nėra multiplayer žaidimo seed.");
  await connection.invoke("CompleteRound", roomCode, seed, number);
  // Briefly keep feedback visible for the last player to answer.
  await new Promise<void>((resolve) => setTimeout(resolve, 1200));
}
