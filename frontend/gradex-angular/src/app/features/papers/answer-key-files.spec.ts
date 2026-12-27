import { AnswerKeySuggestion } from '../../core/api/academic.models';
import { MAXIMUM_KEY_FILE_BYTES, chosenAnswers, initialChoices, keyFileProblem } from './answer-key-files';

const file = (name: string, size: number) => ({ name, size }) as File;
const suggestion = (id: number, change: Partial<AnswerKeySuggestion> = {}): AnswerKeySuggestion => ({
  id, questionId: id, number: String(id), questionText: 'Define power.', answerType: 'short', text: 'Rate of doing work.', numericalAnswer: null, unit: null,
  confidence: 0.93, page: 1, note: null, needsReview: false, usedAt: null, usedBy: null, current: null, ...change,
});

describe('answer key file upload checks', () => {
  it('accepts PDF, JPG and PNG files up to 20 MB', () => {
    expect(keyFileProblem(file('key.pdf', 1000))).toBeNull();
    expect(keyFileProblem(file('KEY.JPEG', 1000))).toBeNull();
    expect(keyFileProblem(file('key.png', MAXIMUM_KEY_FILE_BYTES))).toBeNull();
    expect(keyFileProblem(file('key.docx', 1000))).toContain('PDF, JPG or PNG');
    expect(keyFileProblem(file('key.pdf', 0))).toContain('empty');
    expect(keyFileProblem(file('key.pdf', MAXIMUM_KEY_FILE_BYTES + 1))).toContain('20 MB');
  });
});

describe('choosing answers read from the file', () => {
  it('selects only confident answers that are new to the key', () => {
    const choices = initialChoices([
      suggestion(1), suggestion(2, { needsReview: true, confidence: 0.6 }),
      suggestion(3, { usedAt: '2026-12-23T10:00:00Z' }), suggestion(4, { current: 'Rate of doing work.' }),
    ]);
    expect([1, 2, 3, 4].map(id => choices[id].use)).toEqual([true, false, false, false]);
    expect(choices[2].checked).toBe(false);
  });

  it('needs a person to tick a low-confidence answer before it is used', () => {
    const list = [suggestion(1), suggestion(2, { needsReview: true, confidence: 0.6 })];
    const choices = initialChoices(list);
    choices[2] = { ...choices[2], use: true };
    expect(chosenAnswers(list, choices).problem).toContain('question 2 was read with low confidence');
    choices[2] = { ...choices[2], checked: true };
    const result = chosenAnswers(list, choices);
    expect(result.problem).toBeNull();
    expect(result.answers).toEqual([
      { suggestionId: 1, text: 'Rate of doing work.', numericalAnswer: null, unit: null, checked: false },
      { suggestionId: 2, text: 'Rate of doing work.', numericalAnswer: null, unit: null, checked: true },
    ]);
  });

  it('needs text, and a value for numerical questions', () => {
    const list = [suggestion(1, { answerType: 'numerical', numericalAnswer: null }), suggestion(2)];
    const choices = initialChoices(list);
    choices[2] = { ...choices[2], text: '   ' };
    const problem = chosenAnswers(list, choices).problem!;
    expect(problem).toContain('question 1 needs its numerical answer');
    expect(problem).toContain('question 2 has no answer text');
  });

  it('sends nothing when nothing is selected', () => {
    const list = [suggestion(1, { needsReview: true })];
    expect(chosenAnswers(list, initialChoices(list))).toEqual({ answers: [], problem: null });
  });
});
