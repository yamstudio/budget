import { MutationObserver } from '@tanstack/react-query'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { createQueryClient, holdPage, isSessionExpired, setSessionExpired, signInUrl } from './session'

const http = (status: number) => Object.assign(new Error('http'), { status })
const fail = (status: number) => () => Promise.reject(http(status))

afterEach(() => setSessionExpired(false))

describe('signInUrl', () => {
  it('comes back to the page, with its query', () => {
    expect(signInUrl('/budgets?year=2030')).toBe('/signin?returnUrl=%2Fbudgets%3Fyear%3D2030')
  })
})

describe('a 401', () => {
  it('on a read goes to sign-in, without retrying', async () => {
    const redirect = vi.fn()
    const queryFn = vi.fn(fail(401))

    await expect(createQueryClient(redirect).fetchQuery({ queryKey: ['a'], queryFn })).rejects.toThrow()

    expect(redirect).toHaveBeenCalledTimes(1)
    expect(queryFn).toHaveBeenCalledTimes(1)
  })

  it('on a read while something is being edited keeps the page and marks the session ended', async () => {
    const redirect = vi.fn()
    const client = createQueryClient(redirect)
    const release = holdPage()

    await expect(client.fetchQuery({ queryKey: ['a'], queryFn: fail(401) })).rejects.toThrow()
    expect(redirect).not.toHaveBeenCalled()
    expect(isSessionExpired()).toBe(true)

    release()
    await expect(client.fetchQuery({ queryKey: ['b'], queryFn: fail(401) })).rejects.toThrow()
    expect(redirect).toHaveBeenCalledTimes(1)
  })

  it('on a save keeps the page and marks the session ended, until something succeeds', async () => {
    const redirect = vi.fn()
    const client = createQueryClient(redirect)

    await expect(new MutationObserver(client, { mutationFn: fail(401) }).mutate()).rejects.toThrow()
    expect(redirect).not.toHaveBeenCalled()
    expect(isSessionExpired()).toBe(true)

    await new MutationObserver(client, { mutationFn: () => Promise.resolve(1) }).mutate()
    expect(isSessionExpired()).toBe(false)
  })

  it('is the only status treated this way', async () => {
    const redirect = vi.fn()
    const client = createQueryClient(redirect)

    await expect(client.fetchQuery({ queryKey: ['b'], queryFn: fail(403), retry: false })).rejects.toThrow()
    await expect(new MutationObserver(client, { mutationFn: fail(500) }).mutate()).rejects.toThrow()

    expect(redirect).not.toHaveBeenCalled()
    expect(isSessionExpired()).toBe(false)
  })
})
