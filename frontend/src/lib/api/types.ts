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
