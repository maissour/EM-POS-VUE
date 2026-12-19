/**
 * Types for gridvuejs 0.2.0: its package.json points to dist/index.d.ts, which is not published.
 * Written from the component's code; remove this file once the package ships its own types.
 */
declare module 'gridvuejs' {
  import type { DefineComponent } from 'vue'

  export const SortDirection: { readonly ascending: 'asc'; readonly descending: 'desc' }

  export interface GridColumn {
    /** Key of the row object shown in this column (also the name of the `cell-<field>` slot). */
    field: string
    /** Header text (the grid capitalizes its first letter). */
    title: string
    hidden?: boolean
    filterable?: boolean
    filterCell?: 'textFilter' | 'dateFilter' | 'dropDownlistFilter'
    /** Date format such as dd/mm/yyyy, for Date or ISO string values. */
    format?: string
  }

  export interface GridTableProps {
    /** Read once when the grid mounts: give the grid a new :key to apply changed columns. */
    columns: GridColumn[]
    dataItems: object[]
    rowId?: string
    /** Height in px; 0 (default) fills the parent. */
    customHeight?: number
    filterable?: boolean
    groupable?: boolean
    isClientSort?: boolean
    isClientFilter?: boolean
  }

  export const GridTable: DefineComponent<GridTableProps>
  export default GridTable
}
