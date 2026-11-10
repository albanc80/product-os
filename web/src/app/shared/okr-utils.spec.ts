import { describe, it, expect } from 'vitest';
import { keyResultProgress, okrProgress, okrSeverity } from './okr-utils';
import type { KeyResult, Objective, OkrStatus } from '../core/models';

function keyResult(overrides: Partial<KeyResult> = {}): KeyResult {
  return {
    id: 'kr',
    objectiveId: 'obj',
    description: 'A key result',
    status: 'InProgress',
    ...overrides,
  };
}

function objective(overrides: Partial<Objective> = {}): Objective {
  return {
    id: 'obj',
    title: 'An objective',
    status: 'InProgress',
    keyResults: [],
    ...overrides,
  };
}

describe('okrSeverity', () => {
  const cases: [OkrStatus, string][] = [
    ['Done', 'success'],
    ['OnTrack', 'info'],
    ['InProgress', 'info'],
    ['AtRisk', 'danger'],
    ['Planned', 'secondary'],
    ['NotStarted', 'secondary'],
  ];

  it.each(cases)('maps %s to %s', (status, expected) => {
    expect(okrSeverity(status)).toBe(expected);
  });
});

describe('keyResultProgress', () => {
  it('returns 100 immediately when the key result is Done', () => {
    expect(keyResultProgress(keyResult({ status: 'Done', target: '10', current: '2' }))).toBe(100);
  });

  it('interpolates between baseline and target', () => {
    expect(
      keyResultProgress(keyResult({ baseline: '0', target: '100', current: '25' })),
    ).toBe(25);
  });

  it('treats a missing baseline as zero', () => {
    expect(keyResultProgress(keyResult({ target: '200', current: '50' }))).toBe(25);
  });

  it('parses numbers embedded in text and strips thousands separators', () => {
    expect(
      keyResultProgress(keyResult({ baseline: '1,000 ms', target: '2,000 ms', current: '1,500 ms' })),
    ).toBe(50);
  });

  it('clamps below zero and above one hundred', () => {
    expect(keyResultProgress(keyResult({ baseline: '0', target: '10', current: '-5' }))).toBe(0);
    expect(keyResultProgress(keyResult({ baseline: '0', target: '10', current: '50' }))).toBe(100);
  });

  it('handles a baseline equal to the target', () => {
    expect(keyResultProgress(keyResult({ baseline: '5', target: '5', current: '5' }))).toBe(100);
    expect(keyResultProgress(keyResult({ baseline: '5', target: '5', current: '4' }))).toBe(0);
  });

  it('returns null when target or current is not numeric', () => {
    expect(keyResultProgress(keyResult({ target: 'soon', current: '5' }))).toBeNull();
    expect(keyResultProgress(keyResult({ target: '10' }))).toBeNull();
  });
});

describe('okrProgress', () => {
  it('averages the measurable key results', () => {
    const obj = objective({
      keyResults: [
        keyResult({ baseline: '0', target: '100', current: '20' }),
        keyResult({ baseline: '0', target: '100', current: '40' }),
      ],
    });
    expect(okrProgress(obj)).toBe(30);
  });

  it('ignores non-numeric key results when averaging', () => {
    const obj = objective({
      keyResults: [
        keyResult({ baseline: '0', target: '100', current: '80' }),
        keyResult({ target: 'tbd', current: 'tbd' }),
      ],
    });
    expect(okrProgress(obj)).toBe(80);
  });

  it('returns 100 when the objective itself is Done and nothing is measurable', () => {
    const obj = objective({ status: 'Done', keyResults: [keyResult({ status: 'NotStarted' })] });
    expect(okrProgress(obj)).toBe(100);
  });

  it('falls back to zero when no key result is measurable and the objective is unfinished', () => {
    // Non-Done key results with no numeric target/current are unmeasurable, so progress can't be
    // computed and the objective isn't complete.
    const obj = objective({
      keyResults: [
        keyResult({ status: 'InProgress' }),
        keyResult({ status: 'NotStarted' }),
      ],
    });
    expect(okrProgress(obj)).toBe(0);
  });

  it('counts a Done key result as fully measured when averaging', () => {
    const obj = objective({
      keyResults: [
        keyResult({ status: 'Done' }),
        keyResult({ baseline: '0', target: '100', current: '50' }),
      ],
    });
    expect(okrProgress(obj)).toBe(75);
  });

  it('returns 0 for an objective with no key results', () => {
    expect(okrProgress(objective())).toBe(0);
  });
});
