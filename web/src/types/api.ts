export type RoleName = 'Admin' | 'Encargado' | 'Tecnico' | 'Consulta';

export type AssetStatus = 'Active' | 'InRepair' | 'Retired' | 'Lost';
export type MaintenanceType = 'Preventive' | 'Corrective';
export type NotificationType = 'MaintenanceDue' | 'MaintenanceOverdue' | 'WarrantyExpiring' | 'WarrantyExpired';
export type NotificationStatus = 'Pending' | 'Sent' | 'Failed' | 'Read';

export interface UserSummary {
  id: string;
  email: string;
  fullName: string;
  department: string | null;
  isActive: boolean;
  roles: RoleName[];
}

export interface AuthResponse {
  accessToken: string;
  expiresAt: string;
  user: UserSummary;
}

export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
}

export interface LocationDto {
  id: string;
  parentId: string | null;
  parentName: string | null;
  name: string;
  code: string;
  description: string | null;
  createdAt: string;
}

export interface AssetCategoryDto {
  id: string;
  name: string;
  description: string | null;
  defaultMaintenanceDays: number | null;
  createdAt: string;
}

export interface AssignmentDto {
  id: string;
  assetId: string;
  assetName: string;
  assetInternalTag: string;
  assetPublicCode: string;
  assigneeUserId: string | null;
  assigneeName: string;
  department: string | null;
  assignedAt: string;
  returnedAt: string | null;
  deliveredByUserId: string;
  deliveredByName: string | null;
  notes: string | null;
  returnNotes: string | null;
}

export interface WarrantyDto {
  id: string;
  assetId: string;
  provider: string;
  startDate: string;
  endDate: string;
  terms: string | null;
  createdAt: string;
}

export interface MaintenancePlanDto {
  id: string;
  assetId: string;
  title: string;
  description: string | null;
  intervalDays: number;
  nextDueDate: string;
  responsibleUserId: string | null;
  responsibleUserName: string | null;
  isActive: boolean;
  createdAt: string;
  updatedAt: string;
}

export interface MaintenanceRecordDto {
  id: string;
  assetId: string;
  maintenancePlanId: string | null;
  maintenancePlanTitle: string | null;
  type: MaintenanceType;
  performedAt: string;
  technicianUserId: string;
  technicianName: string | null;
  description: string;
  cost: number | null;
  partsUsed: string | null;
  nextDueDateCalculated: string | null;
  createdAt: string;
}

export interface AttachmentDto {
  id: string;
  assetId: string;
  maintenanceRecordId: string | null;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  uploadedByUserId: string;
  uploadedByName: string | null;
  uploadedAt: string;
}

export interface AssetListItem {
  id: string;
  publicCode: string;
  internalTag: string;
  name: string;
  categoryId: string;
  categoryName: string;
  brand: string | null;
  model: string | null;
  status: AssetStatus;
  locationId: string;
  locationName: string;
  department: string | null;
  currentAssigneeName: string | null;
  nextMaintenanceDueDate: string | null;
  warrantyEndDate: string | null;
}

export interface AssetDetail {
  id: string;
  publicCode: string;
  internalTag: string;
  name: string;
  categoryId: string;
  categoryName: string;
  brand: string | null;
  model: string | null;
  serialNumber: string | null;
  purchaseDate: string | null;
  purchaseCost: number | null;
  supplier: string | null;
  status: AssetStatus;
  locationId: string;
  locationName: string;
  department: string | null;
  notes: string | null;
  qrUrl: string;
  createdAt: string;
  updatedAt: string;
  currentAssignment: AssignmentDto | null;
  warranties: WarrantyDto[];
  maintenancePlans: MaintenancePlanDto[];
  maintenanceRecords: MaintenanceRecordDto[];
  attachments: AttachmentDto[];
}

export interface PublicAsset {
  publicCode: string;
  internalTag: string;
  name: string;
  status: AssetStatus;
  contactNotice: string;
}

export interface UpcomingItem {
  kind: 'Maintenance' | 'Warranty';
  entityId: string;
  assetId: string;
  assetName: string;
  assetInternalTag: string;
  assetPublicCode: string;
  title: string;
  dueDate: string;
  daysRemaining: number;
}

export interface DashboardSummary {
  totalAssets: number;
  activeAssets: number;
  inRepairAssets: number;
  retiredOrLostAssets: number;
  assignedAssets: number;
  overdueMaintenances: number;
  dueSoonMaintenances: number;
  expiringWarranties: number;
  unreadNotifications: number;
  upcomingItems: UpcomingItem[];
}

export interface NotificationDto {
  id: string;
  assetId: string | null;
  assetName: string | null;
  assetPublicCode: string | null;
  type: NotificationType;
  channel: string;
  title: string;
  message: string;
  status: NotificationStatus;
  createdAt: string;
  sentAt: string | null;
  readAt: string | null;
}

export interface AuditLogDto {
  id: string;
  assetId: string | null;
  userId: string | null;
  userEmail: string | null;
  action: string;
  entityName: string;
  entityId: string;
  changesJson: string;
  ipAddress: string | null;
  createdAt: string;
}

export interface CsvImportResult {
  totalRows: number;
  createdCount: number;
  errors: { rowNumber: number; error: string }[];
}

export interface AlertEvaluationResult {
  notificationsCreated: number;
  emailsSent: number;
  emailsFailed: number;
}
