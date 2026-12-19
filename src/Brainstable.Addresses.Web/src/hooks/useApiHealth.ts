import { useCallback, useEffect, useState } from 'react'
import { apiClient, isAbortError } from '../api/client'

export type ApiHealthStatus = 'checking' | 'online' | 'offline'

export function useApiHealth() {
  const [status, setStatus] = useState<ApiHealthStatus>('checking')

  const checkHealth = useCallback(async (signal?: AbortSignal) => {
    setStatus('checking')
    try {
      await apiClient.checkHealth(signal)
      setStatus('online')
    } catch (error) {
      if (!isAbortError(error)) {
        setStatus('offline')
      }
    }
  }, [])

  useEffect(() => {
    const controller = new AbortController()
    apiClient
      .checkHealth(controller.signal)
      .then(() => setStatus('online'))
      .catch((error: unknown) => {
        if (!isAbortError(error)) {
          setStatus('offline')
        }
      })
    return () => controller.abort()
  }, [])

  const reportOnline = useCallback(() => setStatus('online'), [])
  const reportOffline = useCallback(() => setStatus('offline'), [])

  return { status, checkHealth, reportOnline, reportOffline }
}
