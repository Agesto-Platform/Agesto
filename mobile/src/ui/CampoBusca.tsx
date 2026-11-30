import { View, TextInput, Pressable } from 'react-native'
import { Ionicons } from '@expo/vector-icons'
import { criarEstilos, radius, space, font, useCores } from './theme'

/** Campo de busca com lupa e botão de limpar (I1). */
export function CampoBusca({
  valor,
  onChange,
  placeholder,
}: {
  valor: string
  onChange: (v: string) => void
  placeholder: string
}) {
  const styles = useEstilos()
  const cores = useCores()
  return (
    <View style={styles.campo}>
      <Ionicons name="search" size={17} color={cores.ink4} />
      <TextInput
        value={valor}
        onChangeText={onChange}
        placeholder={placeholder}
        placeholderTextColor={cores.ink4}
        accessibilityLabel={placeholder}
        autoCorrect={false}
        returnKeyType="search"
        style={styles.input}
      />
      {valor ? (
        <Pressable onPress={() => onChange('')} accessibilityLabel="Limpar busca" hitSlop={10}>
          <Ionicons name="close-circle" size={18} color={cores.ink4} />
        </Pressable>
      ) : null}
    </View>
  )
}

const useEstilos = criarEstilos((cores) => ({
  campo: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: space(2),
    backgroundColor: cores.surface,
    borderWidth: 1,
    borderColor: cores.line,
    borderRadius: radius.sm,
    paddingHorizontal: space(3),
  },
  input: { fontFamily: font.regular, flex: 1, fontSize: 15, color: cores.ink, paddingVertical: space(2.5) },
}))
