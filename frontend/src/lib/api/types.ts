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
};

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
