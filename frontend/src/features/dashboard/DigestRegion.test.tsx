/** Plan 049 FE2 (TP-102): Home's Digest region, its cards and Summarise. */
import type { QueryClient } from '@tanstack/react-query'
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import { useHomeActivity } from '../../api/queries'
import type { AiJob, Digest, HomePeriod, PermissionKey } from '../../api/types'
import { TooltipProvider } from '../../components/ui'
import { aDigest, aHomeActivity, aProject, anAiJob, anAssistStatus } from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { TestProviders } from '../../test/TestProviders'
import { forgetModelKey, saveModelKey } from '../assistant/keyStore'
import { DigestRegion } from './DigestRegion'

const PROJECTS = [aProject({ id: 'p1', key: 'PRJ' })]

interface World {
  digests: Digest[]
  ai: boolean
  keys: PermissionKey[]
  job: AiJob
}

function serve(overrides: Partial<World> = {}) {
  const world: World = {
    digests: [],
    ai: true,
    keys: MEMBER_KEYS,
    job: anAiJob({ kind: 'digest.write', waitingReason: 'NEEDS_A_PERSON' }),
    ...overrides,
  }
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/home/activity')) return aHomeActivity({ digests: world.digests })
    if (path === '/assist') return anAssistStatus(world.ai ? {} : { enabled: false, models: [] })
    if (path.startsWith('/me/permissions')) return heldPermissions(world.keys)
    if (path === '/projects/p1/ai-jobs/aj1') return world.job
    throw new Error(`unmocked read: ${path}`)
  }) as never)
  vi.spyOn(api, 'post').mockResolvedValue(world.job as never)
  return world
}

/** The period is the page's filter, which this stands in for. */
function Region({ projectId }: { projectId?: string }) {
  const [since, setSince] = useState<HomePeriod>('7d')
  const query = useHomeActivity(projectId, since)
  return (
    <>
      <button type="button" onClick={() => setSince('30d')}>
        30 days
      </button>
      <DigestRegion query={query} projects={PROJECTS} projectId={projectId} since={since} noProject={false} />
    </>
  )
}

let client: QueryClient

function open(projectId?: string) {
  const user = userEvent.setup()
  client = createTestQueryClient()
  render(
    <TestProviders client={client} userId="u1">
      <TooltipProvider>
        <Region projectId={projectId} />
      </TooltipProvider>
    </TestProviders>,
  )
  return user
}

/** Waits for every read, so that a control's absence is the answer and not the wait for it. */
const settled = () => waitFor(() => expect(client.isFetching()).toBe(0))

const summarise = () => screen.findByRole('button', { name: 'Summarise PRJ' })

/** A permission gate draws a new node as it opens, so the button is looked up again each time. */
async function press(user: ReturnType<typeof userEvent.setup>) {
  await summarise()
  const button = () => screen.getByRole('button', { name: 'Summarise PRJ' })
  await waitFor(() => expect(button()).toBeEnabled())
  await user.click(button())
}

beforeEach(() => {
  vi.restoreAllMocks()
  forgetModelKey('u1')
})

afterEach(() => vi.unstubAllGlobals())

describe('DigestRegion', () => {
  it('draws the digest as text, with no link or markup made of it, and says AI wrote it, over what and when', async () => {
    const body = 'PRJ-1 is done. [See it](https://example.test) <b>now</b> **today**'
    serve({
      digests: [aDigest({ body, periodFrom: '2027-01-14T00:00:00Z', periodTo: '2027-01-20T09:00:00Z', writtenAt: '2027-01-20T09:05:00Z' })],
    })
    open()

    const card = await screen.findByTestId('Home.Digest.Card')

    expect(within(card).getByText(body)).toBeInTheDocument()
    expect(within(card).queryByRole('link')).not.toBeInTheDocument()
    expect(card).toHaveTextContent('Written by AI · 2027-01-14 to 2027-01-20 · written 2027-01-20 09:05 UTC')
  })

  it('keeps an existing digest and offers no Summarise with AI off', async () => {
    serve({ ai: false, digests: [aDigest()] })
    open('p1')
    await settled()

    expect(screen.getByTestId('Home.Digest.Card')).toHaveTextContent('PRJ-1 was finished by A. Person.')
    expect(screen.queryByTestId('Home.SummariseButton')).not.toBeInTheDocument()
  })

  it.each<[string, boolean, string | undefined, string]>([
    ['AI on and no project picked', true, undefined, 'Pick a project to get a digest'],
    ['AI off and no project picked', false, undefined, 'No digest in the last 7 days'],
    ['AI off and a project picked', false, 'p1', 'No digest in the last 7 days'],
  ])('with no digest, %s, says so', async (_, ai, projectId, words) => {
    serve({ ai })
    open(projectId)
    await settled()

    expect(screen.getByText(words)).toBeInTheDocument()
    expect(screen.queryByTestId('Home.Digest.Card')).not.toBeInTheDocument()
  })

  it('offers Summarise for the picked project while it has no digest', async () => {
    serve()
    open('p1')

    expect(await summarise()).toBeInTheDocument()
    expect(screen.getByTestId('Home.Digest.Card')).toHaveTextContent('No digest in the last 7 days.')
  })

  it('disables Summarise for a reader who may not contribute', async () => {
    serve({ keys: [] })
    open('p1')
    await summarise()
    await settled()

    expect(screen.getByRole('button', { name: 'Summarise PRJ' })).toBeDisabled()
  })

  it('offers a key when the job waits for one', async () => {
    serve()
    const user = open('p1')

    await press(user)

    expect(await screen.findByRole('link', { name: 'Add your AI key' })).toHaveAttribute('href', '/account/ai')
    expect(screen.getByRole('status')).toHaveTextContent('Waiting for a key.')
  })

  it('keeps saying a digest is being written after the period changes', async () => {
    saveModelKey('u1', { key: 'sk-ant-test-0000', provider: 'anthropic', model: 'claude-sonnet-5-5', remembered: false })
    const world = serve()
    vi.stubGlobal('fetch', async () => {
      world.job = { ...world.job, state: 'RUNNING', waitingReason: null }
      return new Response(null, { status: 202 })
    })
    const user = open('p1')
    await press(user)
    await waitFor(() => expect(screen.getByRole('status')).toHaveTextContent('The digest is being written.'))
    await settled()

    await user.click(screen.getByRole('button', { name: '30 days' }))
    await settled()

    expect(screen.getByRole('status')).toHaveTextContent('The digest is being written.')
  })

  it('says why a job still waits when a key is held', async () => {
    saveModelKey('u1', { key: 'sk-ant-test-0000', provider: 'anthropic', model: 'claude-sonnet-5-5', remembered: false })
    vi.stubGlobal('fetch', async () => new Response(null, { status: 202 }))
    serve({ job: anAiJob({ kind: 'digest.write', waitingReason: 'BUDGET_SPENT' }) })
    const user = open('p1')

    await press(user)

    await waitFor(() => expect(screen.getByRole('status')).toHaveTextContent(/budget/i))
    expect(screen.queryByTestId('Home.Digest.AddKeyLink')).not.toBeInTheDocument()
  })

  it('says a failed job could not write it, and links to AI work', async () => {
    serve({ job: anAiJob({ kind: 'digest.write', state: 'FAILED', waitingReason: null }) })
    const user = open('p1')

    await press(user)

    expect(await screen.findByRole('link', { name: 'See AI work' })).toHaveAttribute('href', '/projects/p1/ai')
    expect(screen.getByRole('status')).toHaveTextContent('The digest could not be written.')
  })

  it('shows why the gateway would not run it, with the way to the key', async () => {
    saveModelKey('u1', { key: 'sk-ant-test-0000', provider: 'anthropic', model: 'claude-sonnet-5-5', remembered: false })
    vi.stubGlobal('fetch', async () =>
      new Response(JSON.stringify({ code: 'byo_key_rejected' }), { status: 400, headers: { 'content-type': 'application/json' } }),
    )
    serve()
    const user = open('p1')

    await press(user)

    expect(await screen.findByTestId('Home.Digest.RunFailed')).toHaveTextContent('Your key was refused')
    expect(screen.getByRole('link', { name: 'Check your key' })).toHaveAttribute('href', '/account/ai')
  })
})
