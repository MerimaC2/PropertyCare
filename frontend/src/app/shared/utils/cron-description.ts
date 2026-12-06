const DAY_NAMES = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];

const isNumber = (value: string): boolean => /^\d+$/.test(value);

const ordinal = (day: number): string => {
  if (day % 100 >= 11 && day % 100 <= 13) return `${day}th`;
  return `${day}${['th', 'st', 'nd', 'rd'][day % 10] ?? 'th'}`;
};

/**
 * Plain-English text for the simple cron schedules the jobs use: daily, weekly and monthly at a
 * fixed time. Anything more complex is shown as the expression itself.
 *   "0 8 * * *" -> "Every day at 08:00"
 *   "0 6 * * 1" -> "Every Monday at 06:00"
 *   "0 7 1 * *" -> "On the 1st of every month at 07:00"
 */
export function describeCron(expression: string): string {
  const parts = expression.trim().split(/\s+/);
  if (parts.length !== 5) return expression;

  const [minute, hour, dayOfMonth, month, dayOfWeek] = parts;
  if (!isNumber(minute) || !isNumber(hour) || month !== '*') return expression;

  const time = `${hour.padStart(2, '0')}:${minute.padStart(2, '0')}`;

  if (dayOfMonth === '*' && dayOfWeek === '*') {
    return `Every day at ${time}`;
  }
  if (dayOfMonth === '*' && isNumber(dayOfWeek) && +dayOfWeek <= 7) {
    return `Every ${DAY_NAMES[+dayOfWeek % 7]} at ${time}`;
  }
  if (isNumber(dayOfMonth) && dayOfWeek === '*') {
    return `On the ${ordinal(+dayOfMonth)} of every month at ${time}`;
  }
  return expression;
}
