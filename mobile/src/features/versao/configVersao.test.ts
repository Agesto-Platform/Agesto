import { describe, it, expect } from '@jest/globals'
import { precisaAtualizar } from './precisaAtualizar'

// O aviso de APK velho compara Updates.runtimeVersion com a versão mínima da API.
// Isso só funciona se o runtime for a "version" do app.json (1.2.3): com a política
// fingerprint ou sem runtimeVersion, o aviso nunca aparece, sem erro nenhum (MOB-09).
const { expo } = require('../../../app.json') as {
  expo: { version: string; runtimeVersion?: { policy?: string }; updates?: { url?: string }; extra?: { eas?: { projectId?: string } } }
}

describe('configuração de versão do APK (MOB-09)', () => {
  it('o runtime do expo-updates é a versão do app', () => {
    expect(expo.runtimeVersion?.policy).toBe('appVersion')
    expect(expo.version).toMatch(/^\d+\.\d+\.\d+$/)
  })

  it('a versão do app é comparável com a mínima da API', () => {
    expect(precisaAtualizar(expo.version, '999.0.0')).toBe(true)
  })

  it('as atualizações apontam para o projeto EAS do app', () => {
    expect(expo.updates?.url).toBe(`https://u.expo.dev/${expo.extra?.eas?.projectId}`)
  })
})
