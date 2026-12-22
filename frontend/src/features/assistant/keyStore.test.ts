import { describe, expect, it } from 'vitest'
import { detectVendor, forgetModelKey, saveModelKey } from './keyStore'

const stored = (user: string) => ({
  tab: sessionStorage.getItem(`tcms.ai-key:${user}`),
  device: localStorage.getItem(`tcms.ai-key:${user}`),
})
const modelKey = { key: 'sk-ant-abc1234', provider: 'anthropic', model: 'claude-sonnet-5-5' } as const

describe('the model key in the browser (AC1)', () => {
  it.each([
    ['sk-ant-api03-x', 'anthropic'],
    ['sk-or-v1-x', 'openrouter'],
    ['sk-proj-x', 'openai'],
    ['AIzaSyX', 'google'],
    ['  sk-ant-api03-x  ', 'anthropic'],
    ['hello', null],
  ])('AC1 TP-174 reads the vendor of %j from its prefix', (key, vendor) => {
    expect(detectVendor(key)).toBe(vendor)
  })

  it('AC1 TP-177 keeps it for the tab unless asked to remember it, and never in both', () => {
    saveModelKey('u1', { ...modelKey, remembered: false })
    expect(stored('u1').tab).toContain(modelKey.key)
    expect(stored('u1').device).toBeNull()

    saveModelKey('u1', { ...modelKey, remembered: true })
    expect(stored('u1').tab).toBeNull()
    expect(stored('u1').device).toContain(modelKey.key)
  })

  it('AC1 AC3 TP-177 forgets it from both, and files it per person', () => {
    saveModelKey('u1', { ...modelKey, remembered: true })
    saveModelKey('u2', { ...modelKey, key: 'sk-ant-other', remembered: false })

    forgetModelKey('u1')

    expect(stored('u1')).toEqual({ tab: null, device: null })
    expect(stored('u2').tab).toContain('sk-ant-other')
  })
})
