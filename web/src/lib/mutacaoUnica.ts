import { useCallback, useRef } from 'react'
import {
  useMutation,
  type DefaultError,
  type UseMutationOptions,
  type UseMutationResult,
} from '@tanstack/react-query'

/**
 * `useMutation` com trava contra envio duplo (UX-01), para as mutações que criam
 * registros. O `isPending` do TanStack só chega à tela depois de um render, então
 * um duplo clique rápido em Salvar mandava dois POSTs e criava dois registros.
 *
 * A trava é síncrona: enquanto um envio não termina, um novo `mutate` é ignorado
 * e um novo `mutateAsync` devolve a mesma promessa do envio em andamento.
 */
export function useMutacaoUnica<TData = unknown, TError = DefaultError, TVariables = void, TOnMutateResult = unknown>(
  options: UseMutationOptions<TData, TError, TVariables, TOnMutateResult>,
): UseMutationResult<TData, TError, TVariables, TOnMutateResult> {
  const mutation = useMutation(options)
  const emAndamento = useRef<Promise<TData> | null>(null)
  const { mutateAsync: original } = mutation

  const mutateAsync = useCallback<typeof original>(
    (...args) => {
      if (emAndamento.current) return emAndamento.current
      const envio = original(...args).finally(() => {
        emAndamento.current = null
      })
      emAndamento.current = envio
      return envio
    },
    [original],
  )

  const mutate = useCallback<typeof mutation.mutate>(
    (...args) => {
      // O erro já chega pelo onError e pelo estado da mutação, como no mutate original.
      mutateAsync(...args).catch(() => undefined)
    },
    [mutateAsync],
  )

  return { ...mutation, mutate, mutateAsync }
}
