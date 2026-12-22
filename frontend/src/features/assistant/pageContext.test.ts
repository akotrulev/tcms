import { describe, expect, it } from 'vitest'
import { pageContextOf, projectOf } from './pageContext'

describe('what the assistant is told about the screen (AC2, AC7)', () => {
  it.each([
    ['/issues/PRJ-4', { kind: 'issue', params: { key: 'PRJ-4' } }],
    ['/projects/p1/cases/c1', { kind: 'case', params: { caseId: 'c1' } }],
    ['/projects/p1/cases/c1/edit', { kind: 'case', params: { caseId: 'c1' } }],
    ['/projects/p1/runs/r1/executions/e1', { kind: 'run', params: { runId: 'r1' } }],
    ['/projects/p1/docs/d1', { kind: 'document', params: { pageId: 'd1' } }],
    ['/projects/p1/cases/new', null],
    ['/projects/p1/cases/import', null],
    ['/projects/p1/cases', null],
    ['/my-work', null],
  ])('AC2 TP-172 %s', (path, page) => {
    expect(pageContextOf(path)).toEqual(page)
  })

  it('AC7 TP-172 names a project only inside one', () => {
    expect(projectOf('/projects/p1')).toBe('p1')
    expect(projectOf('/projects/p1/cases/c1')).toBe('p1')
    expect(projectOf('/issues/PRJ-4')).toBeUndefined()
    expect(projectOf('/')).toBeUndefined()
  })
})
