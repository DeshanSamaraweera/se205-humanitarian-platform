// The word is always shown; colour and border weight only add to it.
export default function UrgencyBadge({ level }) {
  return (
    <span className="urgency" data-level={level}>
      {level}
    </span>
  );
}
