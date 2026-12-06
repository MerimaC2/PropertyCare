const DAY_NAMES = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];
const MONTH_NAMES = [
  'January', 'February', 'March', 'April', 'May', 'June',
  'July', 'August', 'September', 'October', 'November', 'December'
];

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

/**
 * The cron expression on the first line and each of its fields in words on the second, for the
 * tooltip on the readable schedule.
 *   "0 6 * * 1" -> "0 6 * * 1\nminute 0 · hour 6 · any day of the month · every month · Monday"
 * Ranges and lists ("1-5", "1,15") are shown as they are, after the field name.
 */
export function explainCron(expression: string): string {
  const parts = expression.trim().split(/\s+/);
  if (parts.length !== 5) return `Cron: ${expression}`;

  const [minute, hour, dayOfMonth, month, dayOfWeek] = parts;
  const field = (value: string, any: string, single: (n: number) => string, name: string): string => {
    if (value === '*') return any;
    if (isNumber(value)) return single(+value);
    return `${name} ${value}`;
  };

  const fields = [
    field(minute, 'every minute', n => `minute ${n}`, 'minute'),
    field(hour, 'every hour', n => `hour ${n}`, 'hour'),
    field(dayOfMonth, 'any day of the month', n => `day ${n} of the month`, 'day of the month'),
    field(month, 'every month', n => MONTH_NAMES[n - 1] ?? `month ${n}`, 'month'),
    field(dayOfWeek, 'any day of the week', n => DAY_NAMES[n % 7] ?? `weekday ${n}`, 'weekday')
  ];
  return `${parts.join(' ')}\n${fields.join(' · ')}`;
}
