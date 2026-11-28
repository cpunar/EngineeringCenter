export interface Device {
  id: number;
  internalId: string;
  model: string;
  serial: string;
  deviceState: number;
  brandName: string;
  deviceTypeName: string;
  departmentId?: number;
  departmentName?: string;
}

// New interface for the paginated response
export interface PaginatedResult {
  totalCount: number;
  page: number;
  pageSize: number;
  devices: Device[];
}

export interface DocumentDto {
  id: number;
  originalFileName: string;
  filePath: string;
  documentTypeName: string;
  createdAt: string;
}

export interface DeviceDetails {
  device: any; 
  documents: DocumentDto[];
}