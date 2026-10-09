import { Box, Chip, Link, Paper, Stack, Tooltip, Typography } from '@mui/material'
import type { ReactNode } from 'react'
import type { ContactInfoDto, PersonalInfoDto, StudentDetailDto } from '../../api/types.gen'
import { DetailList } from '../../components/DetailList'
import { SectionCard } from '../../components/SectionCard'
import { AcademicStatusChip, RegistrationStatusChip } from '../../components/StatusChips'
import { formatDate, formatDateTime, formatPhone } from '../../lib/format'
import { classYearLabel, genderLabels, guardianRelationshipLabels } from '../../lib/labels'

/** Öğrenci bilgilerinin salt okunur gösterimi (öğrenci detayı ve öğrencinin kendi sayfası). */

const phoneLink = (phone: string | null) => (phone ? <Link href={`tel:${phone}`}>{formatPhone(phone)}</Link> : null)
const emailLink = (email: string | null) => (email ? <Link href={`mailto:${email}`}>{email}</Link> : null)

export function PersonalInfoCard({ personal, action }: { personal: PersonalInfoDto; action?: ReactNode }) {
  return (
    <SectionCard title="Kimlik bilgileri" action={action}>
      <DetailList
        items={[
          { label: 'Ad', value: personal.firstName },
          { label: 'Soyad', value: personal.lastName },
          {
            label: 'TC kimlik no',
            value: personal.nationalIdMasked ? (
              <Tooltip title="Danışmanlık için gerekmediğinden gizlilik gereği maskelenmiştir.">
                <span>{personal.nationalId}</span>
              </Tooltip>
            ) : (
              personal.nationalId
            ),
          },
          { label: 'Doğum tarihi', value: formatDate(personal.birthDate) },
          { label: 'Doğum yeri', value: personal.birthPlace },
          { label: 'Cinsiyet', value: genderLabels[personal.gender] },
          { label: 'Uyruk', value: personal.nationality },
        ]}
      />
    </SectionCard>
  )
}

export function SchoolInfoCard({ student, action }: { student: StudentDetailDto; action?: ReactNode }) {
  const { school } = student
  return (
    <SectionCard title="Okul bilgileri" action={action}>
      <DetailList
        items={[
          { label: 'Öğrenci no', value: school.studentNumber },
          { label: 'Fakülte', value: school.department.facultyName },
          { label: 'Bölüm', value: `${school.department.name} (${school.department.code})` },
          { label: 'Sınıf', value: classYearLabel(school.classYear) },
          { label: 'Kayıt tarihi', value: formatDate(school.enrollmentDate) },
          { label: 'Akademik durum', value: <AcademicStatusChip status={student.academicStatus} /> },
        ]}
      />
    </SectionCard>
  )
}

export function ContactInfoCard({ email, contact, action }: { email: string; contact: ContactInfoDto; action?: ReactNode }) {
  return (
    <SectionCard title="İletişim ve adres" action={action}>
      <DetailList
        items={[
          { label: 'E-posta', value: emailLink(email) },
          { label: 'Cep telefonu', value: phoneLink(contact.phone) },
          { label: 'İl / ilçe', value: [contact.address.city, contact.address.district].filter(Boolean).join(' / ') },
          { label: 'Posta kodu', value: contact.address.postalCode },
          { label: 'Açık adres', value: contact.address.addressLine, wide: true },
        ]}
      />
    </SectionCard>
  )
}

export function GuardiansCard({ contact, action }: { contact: ContactInfoDto; action?: ReactNode }) {
  return (
    <SectionCard title="Veli / yakın bilgileri" action={action}>
      {contact.guardians.length === 0 ? (
        <Typography variant="body2" color="text.secondary">
          Veli / yakın bilgisi girilmemiş.
        </Typography>
      ) : (
        <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: 'repeat(2, minmax(0, 1fr))' }, gap: 2 }}>
          {contact.guardians.map((guardian) => (
            <Paper key={guardian.id} variant="outlined" sx={{ p: 2 }}>
              <Stack direction="row" spacing={1} sx={{ alignItems: 'center', flexWrap: 'wrap', rowGap: 0.5, mb: 1 }}>
                <Typography variant="subtitle2">{guardian.fullName}</Typography>
                <Chip label={guardianRelationshipLabels[guardian.relationship]} variant="outlined" />
                {guardian.isEmergencyContact && <Chip label="Acil durumda aranacak" color="warning" variant="outlined" />}
              </Stack>
              <Typography variant="body2">{phoneLink(guardian.phone)}</Typography>
              {guardian.email && <Typography variant="body2">{emailLink(guardian.email)}</Typography>}
            </Paper>
          ))}
        </Box>
      )}
    </SectionCard>
  )
}

export function RegistrationInfoCard({ student }: { student: StudentDetailDto }) {
  const { registration } = student
  return (
    <SectionCard title="Kayıt bilgileri">
      <DetailList
        items={[
          { label: 'Kayıt durumu', value: <RegistrationStatusChip status={registration.status} /> },
          { label: 'Gönderilme', value: formatDateTime(registration.submittedAt) },
          { label: 'İnceleme', value: registration.reviewedAt ? formatDateTime(registration.reviewedAt) : null },
          { label: 'Ret gerekçesi', value: registration.rejectionReason, wide: !!registration.rejectionReason },
          {
            label: 'KVKK onayı',
            value: registration.kvkkConsentedAt
              ? `Sürüm ${registration.kvkkConsentVersion} · ${formatDateTime(registration.kvkkConsentedAt)}`
              : 'Yok (kaydı Öğrenci İşleri açtı)',
          },
          { label: 'Son güncelleme', value: formatDateTime(student.updatedAt) },
        ]}
      />
    </SectionCard>
  )
}
