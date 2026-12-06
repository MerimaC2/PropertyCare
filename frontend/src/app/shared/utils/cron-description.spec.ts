import { describeCron, explainCron } from './cron-description';

describe('describeCron', () => {
  it('reads the daily, weekly and monthly schedules the jobs use', () => {
    expect(describeCron('0 8 * * *')).toBe('Every day at 08:00');
    expect(describeCron('0 6 * * 1')).toBe('Every Monday at 06:00');
    expect(describeCron('0 6 * * 7')).toBe('Every Sunday at 06:00');
    expect(describeCron('0 7 1 * *')).toBe('On the 1st of every month at 07:00');
    expect(describeCron('30 7 22 * *')).toBe('On the 22nd of every month at 07:30');
  });

  it('shows anything more complex as the expression itself', () => {
    expect(describeCron('*/10 * * * *')).toBe('*/10 * * * *');
    expect(describeCron('0 6 * * 1-5')).toBe('0 6 * * 1-5');
    expect(describeCron('not a cron')).toBe('not a cron');
  });
});

describe('explainCron', () => {
  it('explains every field', () => {
    expect(explainCron('0 6 * * 1')).toBe(
      '0 6 * * 1 · minute 0 · hour 6 · any day of the month · every month · Monday'
    );
    expect(explainCron('0 7 1 * *')).toBe(
      '0 7 1 * * · minute 0 · hour 7 · day 1 of the month · every month · any day of the week'
    );
  });

  it('names months and keeps ranges and lists as they are', () => {
    expect(explainCron('0 9 1 3 1-5')).toBe(
      '0 9 1 3 1-5 · minute 0 · hour 9 · day 1 of the month · March · weekday 1-5'
    );
  });

  it('falls back to the raw text when it is not a 5-field expression', () => {
    expect(explainCron('0 6 * *')).toBe('Cron: 0 6 * *');
  });
});
