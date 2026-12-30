/**
 * Closes a dialog after a click next to it, for browsers that do not know `closedby` (Safari before 27.3).
 * @param event The click. One on the backdrop has the dialog as its target, one on the edge of the dialog as well.
 */
export function closeOnBackdrop(event: MouseEvent): void {
  const dialog = event.currentTarget as HTMLDialogElement
  if (event.target !== dialog || 'closedBy' in (dialog as object)) return
  const { left, right, top, bottom } = dialog.getBoundingClientRect()
  const isInside = event.clientX >= left && event.clientX <= right && event.clientY >= top && event.clientY <= bottom
  if (!isInside) dialog.close()
}
