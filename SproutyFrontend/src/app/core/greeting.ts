/** "Good morning" before 12, "Good afternoon" before 17, otherwise "Good evening" (local time). */
export function greeting(date: Date = new Date()): string {
  const h = date.getHours();
  if (h < 12) return 'Good morning';
  if (h < 17) return 'Good afternoon';
  return 'Good evening';
}
