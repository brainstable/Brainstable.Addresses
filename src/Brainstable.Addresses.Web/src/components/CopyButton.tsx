import { Check, Copy } from 'lucide-react'
import { useCopyToClipboard } from '../hooks/useCopyToClipboard'

interface CopyButtonProps {
  text: string
  label?: string
  ariaLabel: string
  className?: string
}

export function CopyButton({
  text,
  label = 'Копировать',
  ariaLabel,
  className = '',
}: CopyButtonProps) {
  const { copied, copy } = useCopyToClipboard()

  return (
    <button
      type="button"
      className={`copy-btn ${className}`.trim()}
      data-copied={copied}
      aria-label={copied ? 'Скопировано' : ariaLabel}
      title={ariaLabel}
      onClick={() => void copy(text)}
    >
      {copied ? (
        <Check size={14} strokeWidth={2.4} aria-hidden="true" />
      ) : (
        <Copy size={14} strokeWidth={2} aria-hidden="true" />
      )}
      <span aria-live="polite">{copied ? 'Скопировано' : label}</span>
    </button>
  )
}
