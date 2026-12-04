import { useCallback, useRef } from 'react'
import {
  DndContext,
  PointerSensor,
  KeyboardSensor,
  useSensor,
  useSensors,
  closestCenter,
} from '@dnd-kit/core'
import {
  SortableContext,
  useSortable,
  sortableKeyboardCoordinates,
  rectSortingStrategy,
} from '@dnd-kit/sortable'
import { Plus, X, GripVertical } from 'lucide-react'
import './AccountTabs.css'

function SortableAccount({ account, position, active, profile, onSelect, onRemove, draggable }) {
  const {
    attributes,
    listeners,
    setNodeRef,
    transform,
    transition,
    isDragging,
  } = useSortable({ id: account.id, disabled: !draggable })

  const name = profile?.trainer?.trim() || `Conta ${position}`
  const level = Number.isFinite(profile?.trainerLevel)
    ? `Lv ${profile.trainerLevel}`
    : profile?.gameLoggedIn === false ? 'Não logado' : 'Verificando…'

  // Cards occupy a compact two-column grid. Preserve their size while dragging.
  const verticalTransform = transform
    ? `translate3d(${transform.x}px, ${transform.y}px, 0px)`
    : undefined

  return (
    <div
      ref={setNodeRef}
      data-account-id={account.id}
      className={`account-tab sortable-account ${active ? 'active' : ''} ${isDragging ? 'is-dragging' : ''}`}
      style={{
        transform: verticalTransform,
        transition,
        zIndex: isDragging ? 50 : undefined,
      }}
    >
      <button
        type="button"
        className="account-select"
        aria-label={`Abrir conta ${position}: ${name}, ${level}`}
        title={draggable ? 'Arraste para mudar a posição da aba' : 'Selecionar conta'}
        onClick={() => onSelect(account.id)}
        {...attributes}
        {...listeners}
      >
        <GripVertical size={13} className="account-grip" />
        <i className={`online-dot ${profile?.gameLoggedIn === true ? '' : 'not-logged'}`} />
        <strong className="account-short-label">C{position}</strong>
        <span className="account-nickname" title={name}>{name}</span>
        <small className="account-level">{level}</small>
      </button>
      <button
        type="button"
        className="account-close"
        aria-label={`Fechar ${name}`}
        onPointerDown={(event) => event.stopPropagation()}
        onClick={() => onRemove(account.id)}
      >
        <X size={14} />
      </button>
    </div>
  )
}

export default function AccountTabs({
  accounts,
  profiles,
  active,
  onActive,
  onRemove,
  onAdd,
  onReorder,
  children,
}) {
  const listRef = useRef(null)
  const limitsRef = useRef(null)
  const sensors = useSensors(
    useSensor(PointerSensor, { activationConstraint: { distance: 8 } }),
    useSensor(KeyboardSensor, { coordinateGetter: sortableKeyboardCoordinates }),
  )

  // Salva os limites da lista ANTES de começar o arraste.
  // A aba não poderá passar da primeira ou da última aba visível.
  const onDragStart = useCallback(() => {
    const list = listRef.current
    if (!list) return

    const items = Array.from(list.querySelectorAll('.sortable-account'))
    if (items.length < 2) {
      limitsRef.current = null
      return
    }

    const viewport = list.getBoundingClientRect()
    const first = items[0].getBoundingClientRect()
    const last = items[items.length - 1].getBoundingClientRect()

    limitsRef.current = {
      left: viewport.left,
      right: viewport.right,
      top: Math.max(viewport.top, first.top),
      bottom: Math.min(viewport.bottom, last.bottom),
    }
  }, [])

  // Mant?m o arraste dentro dos limites verticais da lista.
  const keepInsideTabs = useCallback(({ transform, activeNodeRect }) => {
    const limits = limitsRef.current
    if (!limits || !activeNodeRect) return transform

    const minimum = limits.top - activeNodeRect.top
    const maximum = limits.bottom - activeNodeRect.bottom
    const low = Math.min(minimum, maximum)
    const high = Math.max(minimum, maximum)

    return {
      ...transform,
      x: Math.max(limits.left-activeNodeRect.left, Math.min(limits.right-activeNodeRect.right, transform.x)),
      y: Math.max(low, Math.min(high, transform.y)),
    }
  }, [])

  const clearLimits = useCallback(() => {
    limitsRef.current = null
  }, [])

  const onDragEnd = useCallback(({ active: dragged, over }) => {
    clearLimits()
    // Somente reordena dentro das abas existentes.
    if (
      over && dragged.id !== over.id &&
      accounts.some((a) => a.id === dragged.id) &&
      accounts.some((a) => a.id === over.id)
    ) {
      onReorder(dragged.id, over.id)
    }
  }, [accounts, clearLimits, onReorder])

  return (
    <div className="account-strip">
      <DndContext
        sensors={sensors}
        collisionDetection={closestCenter}
        modifiers={[keepInsideTabs]}
        autoScroll={false}
        onDragStart={onDragStart}
        onDragEnd={onDragEnd}
        onDragCancel={clearLimits}
      >
        <SortableContext
          items={accounts.map((account) => account.id)}
          strategy={rectSortingStrategy}
        >
          <div className="account-list" ref={listRef}>
            {accounts.map((account, index) => (
              <SortableAccount
                key={account.id}
                account={account}
                position={index + 1}
                active={active === account.id}
                profile={profiles?.[account.id]}
                onSelect={onActive}
                onRemove={onRemove}
                draggable={accounts.length > 1}
              />
            ))}
          </div>
        </SortableContext>
      </DndContext>

      {accounts.length < 4 && <>
      <button
        type="button"
        className="add-account"
        title="Adicionar conta"
        aria-label="Adicionar conta"
        onClick={onAdd}
        disabled={accounts.length >= 4}
      >
        <Plus size={14} /><span>Nova conta</span>
      </button>
      </>}
      {children}
      <span className="count-label">{accounts.length}/4 contas</span>
    </div>
  )
}
