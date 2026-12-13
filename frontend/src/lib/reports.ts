export interface DashboardReport {
  startDate: string;
  endDate: string;
  branchId: string | null;
  canViewFinancials: boolean;
  todayGrossRevenue: number;
  periodGrossRevenue: number;
  todayCogs: number | null;
  periodCogs: number | null;
  todayNetProfit: number | null;
  periodNetProfit: number | null;
  totalOrders: number;
  uncostedOrderCount: number;
  activeOpenShifts: number;
  lowStockAlerts: LowStockAlert[];
  topProducts: TopSellingProduct[];
  dailyRevenueTrend: DailyRevenueTrend[];
}

export interface LowStockAlert {
  branchId: string;
  branchName: string;
  rawMaterialId: string;
  rawMaterialName: string;
  unitName: string;
  currentStock: number;
  minimumStock: number;
}

export interface TopSellingProduct {
  productId: string;
  productName: string;
  quantitySold: number;
  revenue: number;
}

export interface DailyRevenueTrend {
  date: string;
  branchId: string;
  branchName: string;
  revenue: number;
}

export interface RevenueByOrderType {
  orderType: string;
  orderCount: number;
  revenue: number;
}

export interface RevenueByPaymentMethod {
  paymentMethod: string;
  orderCount: number;
  revenue: number;
}

export interface ExpenseCategoryBreakdown {
  category: string;
  amount: number;
}

export interface StockCostBreakdown {
  movementType: string;
  cost: number;
}

export interface DailySalesSummary {
  date: string;
  branchId: string;
  branchName: string;
  orderCount: number;
  revenue: number;
}

export interface ProfitLossReport {
  startDate: string;
  endDate: string;
  branchId: string | null;
  revenue: number;
  revenueByOrderType: RevenueByOrderType[];
  revenueByPaymentMethod: RevenueByPaymentMethod[];
  totalCogs: number;
  grossProfit: number;
  grossMarginPercentage: number;
  uncostedOrderCount: number;
  operatingExpenses: number;
  expensesByCategory: ExpenseCategoryBreakdown[];
  wasteAndStaffMealCost: number;
  stockCostsByMovementType: StockCostBreakdown[];
  netProfit: number;
  dailySalesSummary: DailySalesSummary[];
}

export interface ShiftCashDiscrepancy {
  shiftId: string;
  branchId: string;
  branchName: string;
  openedAt: string;
  closedAt: string;
  openedByUserName: string;
  closedByUserName: string | null;
  expectedCash: number;
  actualCash: number;
  cashDifference: number;
  notes: string | null;
}

export interface StockOpnameDiscrepancy {
  stockOpnameId: string;
  branchId: string;
  branchName: string;
  opnameDate: string;
  rawMaterialId: string;
  rawMaterialName: string;
  unitName: string;
  systemStock: number;
  physicalStock: number;
  difference: number;
  reason: string;
  userName: string;
}

export interface DiscrepanciesReport {
  startDate: string;
  endDate: string;
  branchId: string | null;
  shiftCashDiscrepancies: ShiftCashDiscrepancy[];
  stockOpnameDiscrepancies: StockOpnameDiscrepancy[];
}

export function getMonthStartInputValue(today = new Date()): string {
  const localToday = new Date(today.getTime() - today.getTimezoneOffset() * 60_000);
  return `${localToday.toISOString().slice(0, 7)}-01`;
}

export function formatReportDate(date: string): string {
  return new Intl.DateTimeFormat("id-ID", { dateStyle: "medium" }).format(new Date(`${date}T00:00:00`));
}
