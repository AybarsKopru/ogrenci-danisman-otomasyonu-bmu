import HistoryOutlined from '@mui/icons-material/HistoryOutlined'
import { Card, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography } from '@mui/material'
import { useQuery } from '@tanstack/react-query'
import { studentsApi } from '../../api/endpoints'
import { queryKeys } from '../../api/queryKeys'
import { ErrorAlert } from '../../components/ErrorAlert'
import { PageLoader } from '../../components/PageLoader'
import { EmptyState } from '../../components/StatePages'
import { SoftChip } from '../../components/StatusChips'
import { formatDateTime } from '../../lib/format'

/** Öğrencinin danışman atama/aktarma geçmişi (en yeni üstte). */
export function AdvisorHistoryPanel({ studentId }: { studentId: string }) {
  const history = useQuery({ queryKey: queryKeys.students.advisorHistory(studentId), queryFn: () => studentsApi.advisorHistory(studentId) })

  if (history.isPending) return <PageLoader />
  if (history.isError) return <ErrorAlert error={history.error} onRetry={() => void history.refetch()} />
  if (history.data.length === 0) {
    return <EmptyState icon={<HistoryOutlined />} title="Henüz danışman atanmadı" />
  }

  return (
    <Card>
      <TableContainer>
        <Table size="small" aria-label="Danışman geçmişi">
          <TableHead>
            <TableRow>
              <TableCell>Danışman</TableCell>
              <TableCell>Başlangıç</TableCell>
              <TableCell>Bitiş</TableCell>
              <TableCell>Gerekçe</TableCell>
              <TableCell>İşlemi yapan</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {history.data.map((item) => (
              <TableRow key={item.id}>
                <TableCell>
                  {item.advisor.fullName}
                  <Typography variant="caption" color="text.secondary" component="div">
                    {item.advisor.email}
                  </Typography>
                </TableCell>
                <TableCell sx={{ whiteSpace: 'nowrap' }}>{formatDateTime(item.startedAt)}</TableCell>
                <TableCell sx={{ whiteSpace: 'nowrap' }}>
                  {item.endedAt ? formatDateTime(item.endedAt) : <SoftChip label="Devam ediyor" tone="success" />}
                </TableCell>
                <TableCell sx={{ maxWidth: 360, overflowWrap: 'anywhere' }}>{item.reason ?? '—'}</TableCell>
                <TableCell>{item.assignedByName}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </TableContainer>
    </Card>
  )
}
