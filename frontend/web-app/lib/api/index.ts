// ============================================================
// ReliefHub — Central API Client & Domain Modules
// Fully typed against the ASP.NET Core API Contract
// ============================================================

export * from './client';
export * from './requests';
export * from './shelters';
export * from './resources';
export * from './volunteers';
export * from './donations';
export * from './communications';
export * from './partners';
export * from './ai';
export * from './analytics';
export * from './admin';
export * from './crisis';
export * from './notifications';
export * from './households';

export const API_BASE = '/api/proxy';

// Alias getAuditEvents to getAiAuditEvents for compatibility
export { getAiAuditEvents as getAuditEvents } from './ai';
