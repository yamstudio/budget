import { describe, expect, it } from 'vitest'
import { failedToLoad, saveErrorMessage, serverReason, statusOf } from './apiErrors'

const http = (status: number, data?: unknown) => Object.assign(new Error('http'), { status, data })

describe('statusOf', () => {
  it('is the HTTP status, and undefined for anything that is not an HTTP answer', () => {
    expect(statusOf(http(409))).toBe(409)
    expect(statusOf(new TypeError('Failed to fetch'))).toBeUndefined()
    expect(statusOf(null)).toBeUndefined()
    expect(statusOf('boom')).toBeUndefined()
  })
})

describe('serverReason', () => {
  it('reads the first validation error of a problem', () => {
    const data = { status: 400, errors: { Amount: ['amount must have at most two decimal places.'], Date: ['x'] } }
    expect(serverReason(http(400, data))).toBe('amount must have at most two decimal places.')
  })

  it('skips empty error lists, then falls back to detail', () => {
    expect(serverReason(http(400, { errors: { A: [], B: ['second'] } }))).toBe('second')
    expect(serverReason(http(409, { detail: 'Another change saved a budget.' }))).toBe('Another change saved a budget.')
  })

  it('reads a plain-text body and caps its length', () => {
    expect(serverReason(http(400, '  Unknown expense category.  '))).toBe('Unknown expense category.')
    expect(serverReason(http(400, 'x'.repeat(500)))).toHaveLength(200)
  })

  it('never exposes the body of a server error, and tolerates odd bodies', () => {
    expect(serverReason(http(500, { detail: 'stack trace here' }))).toBeUndefined()
    expect(serverReason(http(400, null))).toBeUndefined()
    expect(serverReason(http(400, { errors: 'nope' }))).toBeUndefined()
    expect(serverReason(http(400, ''))).toBeUndefined()
  })
})

describe('saveErrorMessage', () => {
  it('blames the connection only when there was no answer', () => {
    expect(saveErrorMessage(new TypeError('Failed to fetch'))).toBe('Could not save. Check your connection and try again.')
  })

  it('says the server had a problem for a 5xx, without its details', () => {
    const message = saveErrorMessage(http(500, { detail: 'secret' }), 'delete')
    expect(message).toBe('Could not delete: the server had a problem. Try again in a moment.')
  })

  it('passes on the reason when the server refused the values', () => {
    expect(saveErrorMessage(http(400, { errors: { Amount: ['amount must be greater than zero.'] } }))).toBe(
      'Could not save: amount must be greater than zero.'
    )
    expect(saveErrorMessage(http(400))).toBe('Could not save: the server did not accept it.')
  })
})

describe('session ended', () => {
  it('says so for a save', () => {
    expect(saveErrorMessage(http(401))).toBe('Could not save: your session has ended. Sign in, then try again.')
  })

  it('does not replace content that is already on screen, but any other failure still does', () => {
    expect(failedToLoad({ isError: true, error: http(401), data: [1] })).toBe(false)
    expect(failedToLoad({ isError: true, error: http(401), data: undefined })).toBe(true)
    expect(failedToLoad({ isError: true, error: http(500), data: [1] })).toBe(true)
    expect(failedToLoad({ isError: false, error: null, data: [1] })).toBe(false)
  })
})
