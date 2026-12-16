import * as React from "react"
import { cn } from "cn"

// Arabic-Indic (٠-٩) and Eastern Arabic/Persian (۰-۹) digits, plus the Arabic decimal separator (٫).
const NON_LATIN_DIGITS = /[\u0660-\u0669\u06F0-\u06F9\u066B]/g

function toLatinDigits(value: string): string {
  return value.replace(NON_LATIN_DIGITS, (ch) => {
    if (ch === "\u066B") return "."
    const code = ch.charCodeAt(0)
    return String(code >= 0x06f0 ? code - 0x06f0 : code - 0x0660)
  })
}

/**
 * Number-like boxes (phone, height, amounts...): an Arabic keyboard types ٠١٢٣, which the
 * validation (and the API) would reject. They are turned into 0123 as they are typed or pasted.
 */
function isNumberLike(type: string | undefined, inputMode: string | undefined) {
  return type === "tel" || inputMode === "numeric" || inputMode === "decimal" || inputMode === "tel"
}

function Input({ className, type, onChange, ...props }: React.ComponentProps<"input">) {
  const normalize = isNumberLike(type, props.inputMode)
  const handleChange: React.ChangeEventHandler<HTMLInputElement> | undefined =
    normalize && onChange
      ? (event) => {
          const input = event.target
          const fixed = toLatinDigits(input.value)
          if (fixed !== input.value) {
            // Same length (one character for one), so the caret can stay where it was.
            const { selectionStart, selectionEnd } = input
            input.value = fixed
            if (selectionStart !== null && selectionEnd !== null) {
              try {
                input.setSelectionRange(selectionStart, selectionEnd)
              } catch {
                // Some input types (e.g. number) don't support a selection; nothing to keep.
              }
            }
          }
          onChange(event)
        }
      : onChange

  return (
    <input
      type={type}
      data-slot="input"
      className={cn(
        "h-8 w-full min-w-0 rounded-lg border border-input bg-transparent px-2.5 py-1 text-base transition-colors outline-none file:inline-flex file:h-6 file:border-0 file:bg-transparent file:text-sm file:font-medium file:text-foreground placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50 disabled:pointer-events-none disabled:cursor-not-allowed disabled:bg-input/50 disabled:opacity-50 aria-invalid:border-destructive aria-invalid:ring-3 aria-invalid:ring-destructive/20 md:text-sm dark:bg-input/30 dark:disabled:bg-input/80 dark:aria-invalid:border-destructive/50 dark:aria-invalid:ring-destructive/40",
        className
      )}
      onChange={handleChange}
      {...props}
    />
  )
}

export { Input }
