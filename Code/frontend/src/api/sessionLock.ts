import { ApiError } from './error'

const LOCK_DB = 'fs_session_locks'
const LOCK_STORE = 'locks'
const LOCK_KEY = 'session'
const LOCK_TIMEOUT = 60000
const LOCK_HEARTBEAT = 10000
const TAB_ID = `tab-${Math.random().toString(36).slice(2)}-${Date.now()}`
let lockSequence = 0
let localQueue: Promise<unknown> = Promise.resolve()

/** 持锁任务可用来确认租约仍属于自己，再提交结果 */
export interface SessionLease {
  ensureHeld: () => Promise<void>
}

let dbPromise: Promise<IDBDatabase> | null = null

const sleep = (ms: number) => new Promise((resolve) => window.setTimeout(resolve, ms))

/** 打开跨标签页会话锁数据库 */
function openLockDb(): Promise<IDBDatabase> {
  if (!dbPromise) {
    dbPromise = new Promise((resolve, reject) => {
      const request = indexedDB.open(LOCK_DB, 1)
      request.onupgradeneeded = () => {
        const db = request.result
        if (!db.objectStoreNames.contains(LOCK_STORE)) {
          db.createObjectStore(LOCK_STORE, { keyPath: 'key' })
        }
      }
      request.onsuccess = () => resolve(request.result)
      request.onerror = () => reject(request.error)
    })
  }
  return dbPromise
}

/** 用 IndexedDB 串行事务获取会话锁，每次请求使用独立持有标识 */
async function tryAcquireIndexedDbLock(holderId: string): Promise<boolean> {
  if (typeof indexedDB === 'undefined') {
    return false
  }

  const db = await openLockDb()
  return new Promise((resolve, reject) => {
    const transaction = db.transaction(LOCK_STORE, 'readwrite')
    const store = transaction.objectStore(LOCK_STORE)
    const get = store.get(LOCK_KEY)
    get.onsuccess = () => {
      const current = get.result as { owner?: string; expiresAt?: number } | undefined
      if (current && current.owner !== holderId && (current.expiresAt ?? 0) > Date.now()) {
        resolve(false)
        return
      }

      store.put({ key: LOCK_KEY, owner: holderId, expiresAt: Date.now() + LOCK_TIMEOUT })
    }
    transaction.oncomplete = () => resolve(true)
    transaction.onerror = () => reject(transaction.error)
    transaction.onabort = () => resolve(false)
  })
}

/** 释放 IndexedDB 会话锁，只允许持有者本人删除 */
async function releaseIndexedDbLock(holderId: string): Promise<void> {
  try {
    const db = await openLockDb()
    await new Promise<void>((resolve) => {
      const transaction = db.transaction(LOCK_STORE, 'readwrite')
      const store = transaction.objectStore(LOCK_STORE)
      const get = store.get(LOCK_KEY)
      get.onsuccess = () => {
        const current = get.result as { owner?: string } | undefined
        if (current?.owner === holderId) {
          store.delete(LOCK_KEY)
        }
      }
      transaction.oncomplete = () => resolve()
      transaction.onerror = () => resolve()
      transaction.onabort = () => resolve()
    })
  } catch {
    // 释放失败时锁会在过期后被其他标签页接管
  }
}

/** 续期 IndexedDB 锁，只有当前持有者能延长租约 */
async function renewIndexedDbLock(holderId: string): Promise<boolean> {
  const db = await openLockDb()
  return new Promise((resolve, reject) => {
    const transaction = db.transaction(LOCK_STORE, 'readwrite')
    const store = transaction.objectStore(LOCK_STORE)
    const get = store.get(LOCK_KEY)
    let renewed = false
    get.onsuccess = () => {
      const current = get.result as { owner?: string } | undefined
      if (current?.owner !== holderId) {
        return
      }

      store.put({ key: LOCK_KEY, owner: holderId, expiresAt: Date.now() + LOCK_TIMEOUT })
      renewed = true
    }
    transaction.oncomplete = () => resolve(renewed)
    transaction.onerror = () => reject(transaction.error)
    transaction.onabort = () => resolve(false)
  })
}

/** 获取并执行一次锁任务 */
async function runWithLock<T>(task: (lease: SessionLease) => Promise<T>, holderId: string): Promise<T> {
  const locks = (navigator as Navigator & {
    locks?: { request: (name: string, callback: () => Promise<T>) => Promise<T> }
  }).locks

  if (locks?.request) {
    return locks.request('fs_session_lock', () => task({ ensureHeld: async () => undefined }))
  }

  const deadline = Date.now() + LOCK_TIMEOUT
  let acquired = false
  while (Date.now() < deadline) {
    try {
      acquired = await tryAcquireIndexedDbLock(holderId)
    } catch {
      acquired = false
    }

    if (acquired) {
      break
    }

    await sleep(150)
  }

  if (!acquired) {
    throw new ApiError('其他标签页正在更新登录状态，请稍后重试', 409, 409)
  }

  let leaseLost = false
  let heartbeat: number | null = null

  const ensureHeld = async (): Promise<void> => {
    if (leaseLost) {
      throw new ApiError('会话锁已失效，请重试', 409, 409)
    }

    let held = false
    try {
      held = await renewIndexedDbLock(holderId)
    } catch {
      held = false
    }

    if (!held) {
      leaseLost = true
      throw new ApiError('会话锁已失效，请重试', 409, 409)
    }
  }

  const lease: SessionLease = { ensureHeld }

  try {
    heartbeat = window.setInterval(() => {
      void ensureHeld().catch(() => {
        leaseLost = true
      })
    }, LOCK_HEARTBEAT)

    const result = await task(lease)
    return result
  } finally {
    if (heartbeat !== null) {
      window.clearInterval(heartbeat)
    }
    await releaseIndexedDbLock(holderId)
  }
}

/**
 * 在所有标签页之间、以及同一标签页的并发调用之间串行执行会话变更。
 * 本地队列保证同一标签页不会重入，独立 holderId 保证释放时不会误删他人锁。
 */
export function withSessionLock<T>(task: (lease: SessionLease) => Promise<T>): Promise<T> {
  const holderId = `${TAB_ID}-${++lockSequence}`
  const run = localQueue.then(() => runWithLock(task, holderId))
  localQueue = run.then(
    () => undefined,
    () => undefined,
  )
  return run
}
