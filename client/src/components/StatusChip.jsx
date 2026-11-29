// A status as a word with a coloured dot. The word always carries the meaning; colour only adds to it.
export default function StatusChip({ tone = "neutral", children }) {
  return (
    <span className="chip" data-tone={tone}>
      {children}
    </span>
  );
}
