import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { RunWaitingReason } from '../../api/types'
import { aRunMark, aRunRef } from '../../test/fixtures'
import { OutcomeMark, RunMarks } from './RunMarks'

/** Plan 045, S1 — the row's run marks, branch by branch. */

const chip = () => screen.getByTestId('ReleaseContents.RunChip')
const waiting = () => screen.queryByTestId('ReleaseContents.WaitingMark')

describe('the run’s result', () => {
  it.each([
    ['PASS', 'Run 3: Passed'],
    ['FAIL', 'Run 3: Failed'],
    ['NOT_TESTED', 'Run 3: Not tested'],
  ] as const)('reads %s as words beside an icon', (result, text) => {
    render(<RunMarks mark={aRunMark({ number: 3, result })} saving={false} />)

    expect(chip()).toHaveTextContent(text)
    expect(chip()).toContainHTML('<svg')
  })

  it('reads one test’s outcome without a run number', () => {
    render(<OutcomeMark outcome="NOT_RUN" testId="Outcome" />)

    expect(screen.getByTestId('Outcome')).toHaveTextContent(/^Not run$/)
  })

  it('shows the earlier failure that still waits beside a later pass', () => {
    render(<RunMarks mark={aRunMark({ number: 2, failedRun: aRunRef({ number: 1 }) })} saving={false} />)

    expect(chip()).toHaveTextContent('Run 2: Passed')
    expect(screen.getByTestId('ReleaseContents.FailedRunChip')).toHaveTextContent('Run 1: Failed')
  })

  it('shows no earlier run when none waits', () => {
    render(<RunMarks mark={aRunMark()} saving={false} />)

    expect(screen.queryByTestId('ReleaseContents.FailedRunChip')).not.toBeInTheDocument()
  })
})

describe('waiting for a check', () => {
  it.each<[RunWaitingReason, string]>([
    ['MUST_TEST_SCREEN', 'it is must-test and has a screen'],
    ['FAILED', 'the run failed it'],
    ['SCREEN_RETEST', 'it failed on screen and was re-tested by API only'],
    ['PERSON_VERDICT', 'a person recorded another result'],
    ['EARLIER_FAILURE', 'an earlier run’s failure is unanswered'],
  ])('says why for %s', (reason, why) => {
    render(<RunMarks mark={aRunMark({ waiting: reason })} saving={false} />)

    expect(waiting()).toHaveTextContent(`Waiting for your check: ${why}`)
  })

  it('says nothing when the issue does not wait', () => {
    render(<RunMarks mark={aRunMark()} saving={false} />)

    expect(waiting()).not.toBeInTheDocument()
  })

  it('says nothing while a verdict is being saved', () => {
    render(<RunMarks mark={aRunMark({ waiting: 'FAILED' })} saving />)

    expect(waiting()).not.toBeInTheDocument()
  })
})
