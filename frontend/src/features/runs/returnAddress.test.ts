import { describe, expect, it } from 'vitest'
import { executionSearch, returnAddress, returnScreen } from './returnAddress'

describe('returnAddress (051 S5: `from` is followed only inside this app)', () => {
  it.each(['/', '/projects/p1/today', '/projects/p1/board?issue=WEB-214&stack=s1'])('accepts %s', (from) => {
    expect(returnAddress(from)).toBe(from)
  })

  it.each([
    ['nothing', null],
    ['an empty value', ''],
    ['another site', 'https://evil.example'],
    ['a script', 'javascript:alert(1)'],
    ['a relative path', 'projects/p1'],
    ['a protocol-relative host', '//evil.example/x'],
    ['a backslash a browser reads as a slash', '/\\evil.example'],
    ['a tab a browser drops from between two slashes', '/\t/evil.example'],
  ])('refuses %s', (_, from) => {
    expect(returnAddress(from)).toBeNull()
  })
})

describe('returnScreen', () => {
  it.each([
    ['/', 'Today'],
    ['/?project=p1', 'Today'],
    ['/projects/p1/today', 'Today'],
    ['/projects/p1/board?issue=WEB-214', 'Board'],
    ['/projects/p1/ship-room?stack=s1', 'Ship room'],
    ['/projects/p1/ship-room/proof?case=c1', 'Proof map'],
    ['/issues/WEB-214', null],
  ])('names %s as %s', (from, screen) => {
    expect(returnScreen(from)).toBe(screen)
  })
})

describe('executionSearch', () => {
  it.each([
    [null, null, ''],
    ['split', null, '?mode=split'],
    [null, '/projects/p1/board?issue=WEB-214', '?from=%2Fprojects%2Fp1%2Fboard%3Fissue%3DWEB-214'],
    ['grid', '/', '?mode=grid&from=%2F'],
  ])('carries mode %s and from %s', (mode, from, search) => {
    expect(executionSearch(mode, from)).toBe(search)
  })
})
