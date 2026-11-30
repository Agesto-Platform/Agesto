import { View, Text, Pressable } from 'react-native'
import { Ionicons } from '@expo/vector-icons'
import { criarEstilos, radius, space, font, useCores } from './theme'

/** Contador de toque fácil (− valor +). Não desce abaixo de `min`. */
export function Stepper({
  value,
  onChange,
  min = 0,
}: {
  value: number
  onChange: (v: number) => void
  min?: number
}) {
  const styles = useEstilos()
  const cores = useCores()
  return (
    <View style={styles.wrap}>
      <Pressable
        onPress={() => onChange(Math.max(min, value - 1))}
        disabled={value <= min}
        accessibilityRole="button"
        accessibilityLabel="Diminuir"
        style={({ pressed }) => [styles.btn, (pressed || value <= min) && { opacity: 0.5 }]}
      >
        <Ionicons name="remove" size={18} color={cores.ink2} />
      </Pressable>
      <Text style={styles.value}>{value}</Text>
      <Pressable
        onPress={() => onChange(value + 1)}
        accessibilityRole="button"
        accessibilityLabel="Aumentar"
        style={({ pressed }) => [styles.btn, styles.plus, pressed && { opacity: 0.85 }]}
      >
        <Ionicons name="add" size={18} color={cores.onBrand} />
      </Pressable>
    </View>
  )
}

const useEstilos = criarEstilos((cores) => ({
  wrap: { flexDirection: 'row', alignItems: 'center', gap: space(2.5) },
  btn: {
    width: 34,
    height: 34,
    borderRadius: radius.sm,
    borderWidth: 1,
    borderColor: cores.line,
    backgroundColor: cores.surface,
    alignItems: 'center',
    justifyContent: 'center',
  },
  plus: { backgroundColor: cores.brand, borderColor: cores.brand },
  value: { minWidth: 22, textAlign: 'center', fontSize: 16, fontFamily: font.semibold, color: cores.ink },
}))
