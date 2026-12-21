import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { AppShell } from '../../app/AppShell'
import { ColorSchemeProvider } from '../../app/colorScheme'
import { ApiError, api } from '../../api/client'
import type { CompanyStorage, PermissionKey, SystemStorage } from '../../api/types'
import { anAssistStatus, aCompanyStorage, aSystemStorage } from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { StoragePage } from './StoragePage'

const COMPANY_ADMIN: PermissionKey[] = ['company:settings']
const INSTANCE_ADMIN: PermissionKey[] = ['system:settings', 'company:settings']

const ACME = '11111111-1111-4111-8111-111111111111'
const BETA = '22222222-2222-4222-8222-222222222222'

const disk = aSystemStorage({
  diskTotalBytes: 2_000_000_000_000,
  diskFreeBytes: 500_000_000_000,
  companies: [
    { companyId: ACME, name: 'Acme', bytes: 3_200_000_000 },
    { companyId: BETA, name: 'Beta', bytes: 0 },
  ],
})

const usage = aCompanyStorage({
  totalBytes: 1_250_000_000,
  projects: [
    { projectId: ACME, name: 'Online Banking', bytes: 1_200_000_000 },
    { projectId: BETA, name: 'Mobile App', bytes: 50_000_000 },
  ],
})

interface Served {
  keys: PermissionKey[]
  instance?: SystemStorage | Error
  company?: CompanyStorage | Error
}

function mockReads({ keys, instance = disk, company = usage }: Served) {
  return vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(keys)
    // The shell reads whether AI is on (plan 039).
    if (path === '/assist') return anAssistStatus({ enabled: false, models: [] })
    if (path === '/storage-usage/instance') {
      if (instance instanceof Error) throw instance
      return instance
    }
    if (path === '/storage-usage') {
      if (company instanceof Error) throw company
      return company
    }
    return []
  }) as typeof api.get)
}

function show(served: Served) {
  const get = mockReads(served)
  render(
    <TestProviders client={createTestQueryClient()} route="/admin/storage" userId="user-1">
      <StoragePage />
    </TestProviders>,
  )
  const asked = () => get.mock.calls.map(([path]) => path).filter((path) => path.startsWith('/storage'))
  return { asked }
}

const rows = async (testId: string) =>
  (await screen.findAllByTestId(testId)).map((row) =>
    within(row)
      .getAllByRole('cell')
      .map((cell) => cell.textContent),
  )

afterEach(() => {
  vi.restoreAllMocks()
})

describe('J5: check disk use (035 AC14, TP-005)', () => {
  it('opens Storage from the launcher and reads the figures', async () => {
    const user = userEvent.setup()
    mockReads({ keys: COMPANY_ADMIN })
    render(
      <TestProviders client={createTestQueryClient()} route="/my-work" userId="user-1">
        <ColorSchemeProvider>
          <Routes>
            <Route element={<AppShell />}>
              <Route path="/my-work" element={null} />
              <Route path="/admin/storage" element={<StoragePage />} />
            </Route>
          </Routes>
        </ColorSchemeProvider>
      </TestProviders>,
    )

    await user.click(screen.getByTestId('Nav.Launcher'))
    await user.click(await screen.findByRole('menuitem', { name: /^Storage/ }))

    expect(await screen.findByTestId('Storage.Projects.Total')).toHaveTextContent('1.3 GB')
    expect(await rows('Storage.Projects.Row')).toEqual([
      ['Online Banking', '1.2 GB'],
      ['Mobile App', '50 MB'],
    ])
  })
})

describe('who sees what (035 AC14, TP-046)', () => {
  it('shows a Company Admin the projects and no disk', async () => {
    const { asked } = show({ keys: COMPANY_ADMIN })

    expect(await screen.findByTestId('Storage.Projects.Total')).toBeInTheDocument()
    expect(screen.queryByTestId('Storage.Disk')).toBeNull()
    expect(screen.queryByTestId('Storage.Companies')).toBeNull()
    expect(asked()).toEqual(['/storage-usage'])
  })

  it('shows the Instance Admin the disk and every company’s total', async () => {
    show({ keys: INSTANCE_ADMIN })

    const figures = await screen.findByTestId('Storage.Disk')
    await waitFor(() => expect(figures).toHaveTextContent('Total2000 GB'))
    expect(figures).toHaveTextContent('Used1500 GB · 75%')
    expect(figures).toHaveTextContent('Free500 GB')
    expect(screen.queryByTestId('Storage.Disk.Warning')).toBeNull()
    expect(await rows('Storage.Companies.Row')).toEqual([
      ['Acme', '3.2 GB'],
      ['Beta', '0 B'],
    ])
    expect(screen.getByTestId('Storage.Projects')).toBeInTheDocument()
  })

  it('shows the instance regions alone to a holder of system:settings only', async () => {
    const { asked } = show({ keys: ['system:settings'] })

    expect(await screen.findByTestId('Storage.Disk')).toBeInTheDocument()
    expect(screen.queryByTestId('Storage.Projects')).toBeNull()
    await waitFor(() => expect(asked()).toEqual(['/storage-usage/instance']))
  })

  it('warns when the disk is running low', async () => {
    show({ keys: INSTANCE_ADMIN, instance: { ...disk, lowSpace: true, diskFreeBytes: 90_000_000_000 } })

    expect(await screen.findByTestId('Storage.Disk.Warning')).toHaveTextContent('90 GB free')
  })

  it('reads an unmeasured disk as nothing used, not as a failure', async () => {
    show({ keys: INSTANCE_ADMIN, instance: aSystemStorage({ diskTotalBytes: 0, diskFreeBytes: 0 }) })

    await waitFor(() => expect(screen.getByTestId('Storage.Disk')).toHaveTextContent('Used0 B · 0%'))
    expect(await screen.findByTestId('Storage.Companies.Empty')).toBeInTheDocument()
  })

  it('refuses a Member at the address and asks for nothing', async () => {
    const { asked } = show({ keys: MEMBER_KEYS })

    await waitFor(() =>
      expect(screen.getByTestId('Storage.Denied')).toHaveTextContent('company:settings'),
    )
    expect(screen.queryByTestId('Storage.Projects')).toBeNull()
    expect(asked()).toEqual([])
  })

  it('says there are no files yet', async () => {
    show({ keys: COMPANY_ADMIN, company: aCompanyStorage() })

    expect(await screen.findByTestId('Storage.Projects.Empty')).toHaveTextContent('No files yet')
  })
})

describe('each region loads and fails on its own', () => {
  it('keeps the disk figures when the project read fails, and offers a retry', async () => {
    drivingAFailedRead()
    show({ keys: INSTANCE_ADMIN, company: new ApiError(500, 'boom') })

    expect(await screen.findByTestId('Storage.Projects.Error')).toBeInTheDocument()
    expect(screen.getByTestId('Storage.Projects.Retry')).toBeInTheDocument()
    expect(await screen.findAllByTestId('Storage.Companies.Row')).toHaveLength(2)
  })

  it('keeps the projects when the instance read fails', async () => {
    drivingAFailedRead()
    show({ keys: INSTANCE_ADMIN, instance: new ApiError(500, 'boom') })

    expect(await screen.findByTestId('Storage.Disk.Error')).toBeInTheDocument()
    expect(screen.getByTestId('Storage.Companies.Error')).toBeInTheDocument()
    expect(await screen.findAllByTestId('Storage.Projects.Row')).toHaveLength(2)
  })
})
