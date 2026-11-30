import { useCallback, useEffect, useState } from 'react'
import { View, Text, Pressable, ActivityIndicator, Linking } from 'react-native'
import { Ionicons } from '@expo/vector-icons'
import { useFocusEffect } from 'expo-router'
import { Screen } from '@/ui/Screen'
import { criarEstilos, radius, space, font, useCores } from '@/ui/theme'
import { useSairComAviso } from '@/auth/useSairComAviso'
import { db } from '@/db/instance'
import { resumoSincronizacao } from '@/sync/sync'
import { sincronizarUmaVez, useAoSincronizar } from '@/sync/automatica'
import { api } from '@/lib/api'
import type { AppVersao } from '@/types/api'

function fmt(iso: string | null): string {
  if (!iso) return '—'
  return new Date(iso).toLocaleString('pt-BR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' })
}

export default function Mais() {
  const styles = useEstilos()
  const cores = useCores()
  const sair = useSairComAviso()
  const [pendAt, setPendAt] = useState(0)
  const [pendCli, setPendCli] = useState(0)
  const [pendServ, setPendServ] = useState(0)
  const [lastSync, setLastSync] = useState<string | null>(null)
  const [syncing, setSyncing] = useState(false)
  const [flash, setFlash] = useState<string | null>(null)
  const [urlManual, setUrlManual] = useState<string | null>(null)

  // Manual de uso (KAN-42): o link vem da API (App__UrlManual), para trocar de
  // domínio sem APK novo. Sem internet ou sem o link configurado, a linha não aparece.
  useEffect(() => {
    let ativo = true
    api
      .get<AppVersao>('/api/app/versao')
      .then((info) => {
        if (ativo) setUrlManual(info.urlManual ?? null)
      })
      .catch(() => {})
    return () => {
      ativo = false
    }
  }, [])

  const reload = useCallback(async () => {
    const [at, cli, serv, ls] = await Promise.all([
      db.getPendingAtendimentos(),
      db.getPendingClientes(),
      db.getPendingServicos(),
      db.getMeta('lastSync'),
    ])
    setPendAt(at.length)
    setPendCli(cli.filter((c) => c.syncedAt === null).length)
    setPendServ(serv.filter((s) => s.syncedAt === null).length)
    setLastSync(ls)
  }, [])

  useAoSincronizar(reload)
  useFocusEffect(
    useCallback(() => {
      let active = true
      ;(async () => {
        if (active) await reload()
      })()
      return () => {
        active = false
      }
    }, [reload]),
  )

  async function sincronizar() {
    setSyncing(true)
    setFlash(null)
    try {
      // Envia o pendente (se houver) e sempre baixa o que mudou no web.
      setFlash(resumoSincronizacao(await sincronizarUmaVez()))
      await reload()
    } catch {
      setFlash('Falha ao sincronizar. Tente novamente com internet.')
    } finally {
      setSyncing(false)
    }
  }

  const pendentes = pendAt + pendCli + pendServ

  return (
    <Screen>
      <View style={styles.wrap}>
        <Text style={styles.title}>Mais</Text>

        <View style={styles.card}>
          <View style={styles.cardHead}>
            <Ionicons name="sync-outline" size={18} color={cores.brandInk} />
            <Text style={styles.cardTitle}>Sincronização</Text>
          </View>
          <Text style={styles.status}>
            {pendentes === 0
              ? 'Nada pendente de envio.'
              : `${pendAt} atendimento${pendAt === 1 ? '' : 's'}, ${pendCli} cliente${pendCli === 1 ? '' : 's'}${pendServ > 0 ? ` e ${pendServ} serviço${pendServ === 1 ? '' : 's'}` : ''} pendentes de envio.`}
          </Text>
          <Text style={styles.sub}>Última sincronização: {fmt(lastSync)}</Text>
          {flash && <Text style={styles.flash}>{flash}</Text>}
          <Pressable
            onPress={sincronizar}
            disabled={syncing}
            style={({ pressed }) => [styles.syncBtn, (syncing || pressed) && { opacity: 0.6 }]}
          >
            {syncing ? <ActivityIndicator color={cores.onBrand} /> : <Text style={styles.syncText}>Sincronizar agora</Text>}
          </Pressable>
        </View>

        {urlManual && (
          <Pressable
            onPress={() => Linking.openURL(urlManual)}
            accessibilityRole="link"
            style={({ pressed }) => [styles.row, pressed && { opacity: 0.85 }]}
          >
            <Ionicons name="book-outline" size={20} color={cores.brandInk} />
            <Text style={[styles.rowText, { color: cores.ink }]}>Manual de uso</Text>
            <Ionicons name="open-outline" size={16} color={cores.ink3} style={{ marginLeft: 'auto' }} />
          </Pressable>
        )}

        <Pressable onPress={sair} style={({ pressed }) => [styles.row, pressed && { opacity: 0.85 }]}>
          <Ionicons name="log-out-outline" size={20} color={cores.bad} />
          <Text style={styles.rowText}>Sair</Text>
        </Pressable>
      </View>
    </Screen>
  )
}

const useEstilos = criarEstilos((cores) => ({
  wrap: { flex: 1, padding: space(5), gap: space(4) },
  title: { fontSize: 22, fontFamily: font.semibold, color: cores.ink, letterSpacing: -0.3 },

  card: { backgroundColor: cores.surface, borderWidth: 1, borderColor: cores.line, borderRadius: radius.card, padding: space(4), gap: space(2) },
  cardHead: { flexDirection: 'row', alignItems: 'center', gap: space(2) },
  cardTitle: { fontSize: 14.5, fontFamily: font.semibold, color: cores.ink },
  status: { fontFamily: font.regular, fontSize: 14, color: cores.ink2 },
  sub: { fontFamily: font.regular, fontSize: 12.5, color: cores.ink3 },
  flash: { fontSize: 12.5, color: cores.good, fontFamily: font.semibold },
  syncBtn: { marginTop: space(2), backgroundColor: cores.brand, borderRadius: radius.sm, paddingVertical: space(3.25), alignItems: 'center' },
  syncText: { color: cores.onBrand, fontSize: 14.5, fontFamily: font.semibold },

  row: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: space(3),
    backgroundColor: cores.surface,
    borderWidth: 1,
    borderColor: cores.line,
    borderRadius: radius.sm,
    padding: space(4),
  },
  rowText: { fontSize: 15, fontFamily: font.semibold, color: cores.bad },
}))
