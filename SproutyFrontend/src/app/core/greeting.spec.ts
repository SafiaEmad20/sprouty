import { greeting } from './greeting';

describe('greeting', () => {
  it('says good morning before noon', () => expect(greeting(new Date(2026, 11, 12, 9, 0))).toBe('Good morning'));
  it('says good afternoon after noon', () => expect(greeting(new Date(2026, 11, 12, 14, 30))).toBe('Good afternoon'));
  it('says good evening from 5 pm', () => expect(greeting(new Date(2026, 11, 12, 18, 5))).toBe('Good evening'));
});
