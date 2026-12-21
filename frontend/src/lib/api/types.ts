/** Shapes of API responses, as documented in docs/technical/03-api-reference.md. */

export type UserRole = "PlatformOwner" | "Management" | "Manager" | "Doctor" | "Patient";

export type Me = {
  id: string;
  fullName: string;
  phone: string;
  email: string | null;
  role: UserRole;
  hospital: { id: string; slug: string; name: string } | null;
  mustChangePassword: boolean;
  twoStepEnabled: boolean;
};

/** A correct password on an account with two-step login: nothing is signed in yet. */
export type TwoStepChallenge = { twoStepRequired: true; challenge: string; expiresAt: string };

export type TwoStepStatus = { enabled: boolean; recoveryCodesLeft: number };

export type TwoStepSetup = { sharedKey: string; authenticatorUri: string };

export type Paged<T> = { items: T[]; page: number; pageSize: number; totalCount: number; totalPages: number };

export type HospitalStatus = "Active" | "Paused" | "Removed";
export type HospitalPlan = "Basic" | "Standard" | "Premium";

export type PlanLimits = {
  maxDoctors: number | null;
  maxStaff: number | null;
  maxMonthlyAppointments: number | null;
};

export type HospitalSummary = {
  id: string;
  name: string;
  slug: string;
  status: HospitalStatus;
  plan: HospitalPlan;
  city: string | null;
  createdAt: string;
};

export type HospitalDetails = HospitalSummary & {
  limits: PlanLimits;
  timeZoneId: string;
  contactPhone: string | null;
  contactEmail: string | null;
  address: string | null;
  updatedAt: string;
  pausedAt: string | null;
  removedAt: string | null;
};

export type HospitalProfile = {
  name: string;
  slug: string;
  timeZoneId: string;
  contactPhone: string | null;
  contactEmail: string | null;
  address: string | null;
  city: string | null;
};

export type DepartmentSummary = { id: string; name: string; description: string | null };

export type Sex = "Male" | "Female" | "Other" | "Unknown";
export type BloodGroup = "APositive" | "ANegative" | "BPositive" | "BNegative" | "ABPositive" | "ABNegative" | "OPositive" | "ONegative";
export type AllergySeverity = "Unknown" | "Mild" | "Moderate" | "Severe";

export type Allergen = { code: string; name: string; category: "Medicine" | "Food" | "Environmental" | "Other" };

export type PatientProfile = {
  id: string;
  medicalRecordNumber: string;
  isAccountHolder: boolean;
  fullName: string;
  phone: string;
  email: string | null;
  dateOfBirth: string;
  age: number;
  sex: Sex;
  bloodGroup: BloodGroup | null;
  allergies: { code: string; name: string; severity: AllergySeverity; description: string | null }[];
  noKnownAllergies: boolean;
  emergencyContact: { name: string; relationship: string; phone: string } | null;
  nationalIdMasked: string | null;
  receiveReminders: boolean;
  hasLogin: boolean;
};

export type StaffRole = "Management" | "Manager" | "Doctor";

export type StaffSummary = {
  id: string;
  fullName: string;
  phone: string;
  email: string | null;
  role: StaffRole;
  isActive: boolean;
  mustChangePassword: boolean;
  createdAt: string;
  lastLoginAt: string | null;
  twoStepEnabled: boolean;
};

export type StaffWithTemporaryPassword = { staff: StaffSummary; temporaryPassword: string };

export type AuditEntry = {
  id: number;
  occurredAt: string;
  userId: string | null;
  userName: string | null;
  userRole: string | null;
  action: string;
  entityType: string;
  entityId: string | null;
  details: unknown;
  ipAddress: string | null;
};

export type Weekday = "Monday" | "Tuesday" | "Wednesday" | "Thursday" | "Friday" | "Saturday" | "Sunday";
export const WEEKDAYS: Weekday[] = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];

/** A weekly period; times are "HH:mm:ss" local to the hospital. */
export type TimeRange = { day: Weekday; start: string; end: string };

export type HospitalSettings = {
  openingHours: TimeRange[];
  cancellationCutoffMinutes: number;
  bookingWindowDays: number;
  minimumNoticeMinutes: number;
  sendReminders: boolean;
};

export type Holiday = { id: string; date: string; name: string };

export type PersonRef = { id: string; fullName: string };

export type DepartmentAdmin = {
  id: string;
  name: string;
  description: string | null;
  isActive: boolean;
  openingHours: TimeRange[] | null;
  managers: PersonRef[];
  doctorCount: number;
};

export type DoctorAdmin = {
  id: string;
  userId: string;
  fullName: string;
  phone: string;
  accountActive: boolean;
  departmentId: string;
  departmentName: string;
  specialty: string;
  qualifications: string | null;
  registrationNumber: string;
  consultationFee: number;
  slotMinutes: number;
  isAcceptingBookings: boolean;
  bio: string | null;
  schedule: TimeRange[];
};

export type PublicDoctor = {
  id: string;
  fullName: string;
  departmentId: string;
  departmentName: string;
  specialty: string;
  qualifications: string | null;
  consultationFee: number;
  slotMinutes: number;
  bio: string | null;
  schedule: TimeRange[];
};

export type TimeOffStatus = "Requested" | "Approved" | "Declined" | "Cancelled";

export type TimeOff = {
  id: string;
  doctorId: string;
  doctorName: string;
  startsAt: string;
  endsAt: string;
  startDate: string;
  endDate: string;
  allDay: boolean;
  reason: string | null;
  status: TimeOffStatus;
  requestedAt: string;
  decidedByName: string | null;
  decidedAt: string | null;
  decisionNote: string | null;
};

export type CreatedDoctor = { doctor: DoctorAdmin; temporaryPassword: string | null };

export type Slot = { startsAt: string; endsAt: string; localDate: string; localTime: string };
export type DoctorSlots = { doctorId: string; doctorName: string; slotMinutes: number; fee: number; days: { date: string; slots: Slot[] }[] };

export type AppointmentStatus = "Booked" | "CheckedIn" | "InConsultation" | "Completed" | "Cancelled" | "NoShow";
export type AppointmentSource = "Online" | "Desk" | "WalkIn";
export type FeeStatus = "Unpaid" | "Paid" | "Waived";

export type PatientRef = { id: string; fullName: string; medicalRecordNumber: string; phone: string };

export type Appointment = {
  id: string;
  patient: PatientRef;
  doctor: { id: string; fullName: string; departmentName: string };
  startsAt: string;
  endsAt: string;
  localDate: string;
  localTime: string;
  status: AppointmentStatus;
  source: AppointmentSource;
  reason: string | null;
  fee: number;
  feeStatus: FeeStatus;
  patientCanChange: boolean;
  cancellationReason: string | null;
  rescheduleCount: number;
  tokenNumber: number | null;
  checkedInAt: string | null;
  consultationStartedAt: string | null;
  completedAt: string | null;
  paymentMethod: PaymentMethod | null;
  receiptNumber: string | null;
  feeNote: string | null;
  /** Patients still waiting with a lower token, while this one is checked in. */
  peopleAhead: number | null;
};

export const paymentMethods = ["Cash", "Card", "BankTransfer", "MobileWallet"] as const;
export type PaymentMethod = (typeof paymentMethods)[number];

/** One doctor's day: with the doctor, waiting in token order, not arrived, finished. */
export type DoctorDay = {
  doctor: { id: string; fullName: string; departmentName: string };
  date: string;
  nowSeeing: Appointment | null;
  waiting: Appointment[];
  notArrived: Appointment[];
  finished: Appointment[];
  averageWaitMinutes: number;
};

export type Vitals = {
  temperatureC?: number | null;
  pulsePerMinute?: number | null;
  systolicMmHg?: number | null;
  diastolicMmHg?: number | null;
  respiratoryRatePerMinute?: number | null;
  oxygenSaturationPercent?: number | null;
  weightKg?: number | null;
  heightCm?: number | null;
};

export type Diagnosis = { description: string; code: string | null };

export type PrescriptionLine = {
  medicine: string;
  dose: string;
  frequency: string;
  durationDays: number | null;
  instructions: string | null;
  allergyOverrideReason?: string | null;
};

export type Addendum = { at: string; byId: string; byName: string; text: string };

/** A visit as doctors see it (with clinical notes). */
export type Visit = {
  id: string;
  appointmentId: string;
  date: string;
  doctorName: string;
  departmentName: string;
  status: "Draft" | "Final";
  vitals: Vitals | null;
  bodyMassIndex: number | null;
  chiefComplaint: string | null;
  clinicalNotes: string | null;
  diagnoses: Diagnosis[];
  prescription: PrescriptionLine[];
  adviceToPatient: string | null;
  followUpDate: string | null;
  followUpNote: string | null;
  addenda: Addendum[];
  updatedAt: string;
  signedAt: string | null;
};

export type VisitWorkspace = { appointment: Appointment; patient: PatientProfile; visit: Visit | null; canWrite: boolean };

export type PatientHistory = { patient: PatientProfile; visits: Visit[] };

/** A visit as the patient sees it: no clinical notes. */
export type PatientVisit = {
  id: string;
  date: string;
  patientName: string;
  doctorName: string;
  departmentName: string;
  vitals: Vitals | null;
  chiefComplaint: string | null;
  diagnoses: Diagnosis[];
  prescription: PrescriptionLine[];
  adviceToPatient: string | null;
  followUpDate: string | null;
  followUpNote: string | null;
  addenda: string[];
  signedAt: string | null;
};

export type FollowUp = {
  visitId: string;
  patient: PatientRef;
  doctor: { id: string; fullName: string; departmentName: string };
  dueDate: string;
  visitDate: string;
  bookedAppointmentId: string | null;
  bookedFor: string | null;
};

export type UnsignedItem = { appointmentId: string; date: string; localTime: string; patientName: string; hasDraft: boolean };

export type NotificationStatus = "Pending" | "Sent" | "Failed" | "Cancelled" | "Skipped";

export type OutboxMessage = {
  id: string;
  kind: "BookingConfirmed" | "AppointmentMoved" | "AppointmentCancelled" | "Reminder24Hours" | "Reminder2Hours" | "FollowUpDue" | "VisitSummaryReady" | "PasswordResetCode";
  channel: "Email" | "Sms";
  recipient: string;
  subject: string;
  body: string;
  status: NotificationStatus;
  sendAfter: string;
  sentAt: string | null;
  attempts: number;
  lastError: string | null;
  createdAt: string;
};

/** The waiting-room screen: token numbers only. */
export type QueueBoardEntry = {
  doctorId: string;
  doctorName: string;
  departmentName: string;
  nowSeeing: number | null;
  next: number[];
  waiting: number;
};

export type AttentionItem = { appointment: Appointment; problem: string };

export type PatientPasswordReset = { temporaryPassword: string };

/** Stage 8 reports. Counts and money only, never clinical notes. Rates run 0 to 1. */
export type AppointmentCounts = {
  total: number;
  booked: number;
  checkedIn: number;
  inConsultation: number;
  completed: number;
  cancelled: number;
  noShows: number;
  walkIns: number;
  online: number;
  desk: number;
  noShowRate: number | null;
  cancellationRate: number | null;
};

export type HospitalReport = {
  from: string;
  to: string;
  departmentId: string | null;
  totals: AppointmentCounts;
  uniquePatients: number;
  newPatients: number;
  averageWaitMinutes: number | null;
  byDay: { date: string; counts: AppointmentCounts }[];
  byDepartment: { departmentId: string; department: string; counts: AppointmentCounts }[];
  byDoctor: {
    doctorId: string;
    doctor: string;
    department: string;
    counts: AppointmentCounts;
    averageWaitMinutes: number | null;
    averageConsultationMinutes: number | null;
  }[];
  fees: {
    collected: number;
    byMethod: { method: PaymentMethod; count: number; amount: number }[];
    waivedCount: number;
    waivedAmount: number;
    unpaidCount: number;
    unpaidAmount: number;
  };
};

export type TodayReport = {
  date: string;
  doctors: {
    doctorId: string;
    doctor: string;
    department: string;
    booked: number;
    waiting: number;
    inConsultation: number;
    seen: number;
    noShows: number;
    averageWaitMinutes: number | null;
    longestWaitingMinutes: number | null;
  }[];
  waiting: number;
  seen: number;
  noShows: number;
  stillToArrive: number;
  weekAhead: { date: string; counts: AppointmentCounts }[];
};

export type PlatformHospitalRow = {
  hospitalId: string;
  name: string;
  slug: string;
  status: HospitalStatus;
  plan: HospitalPlan;
  activeStaff: number;
  maxStaff: number | null;
  activeDoctors: number;
  maxDoctors: number | null;
  patients: number;
  appointmentsThisMonth: number;
  maxMonthlyAppointments: number | null;
  monthlyUsage: number | null;
  lastLoginAt: string | null;
};

export type PlatformReport = {
  hospitals: number;
  activeHospitals: number;
  patients: number;
  appointmentsThisMonth: number;
  appointmentsLastMonth: number;
  byHospital: PlatformHospitalRow[];
  nearLimits: PlatformHospitalRow[];
};
