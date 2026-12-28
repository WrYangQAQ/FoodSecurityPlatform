import { StageType } from '@/api/types'
import { stageTypeOptions } from './enums'

export interface PayloadFieldTemplate {
  key: string
  label: string
  placeholder?: string
  type: 'string' | 'number' | 'boolean'
}

/** 各环节的推荐业务字段，用于可视化录入与公开页字段中文展示 */
export const payloadTemplates: Record<StageType, PayloadFieldTemplate[]> = {
  [StageType.Farming]: [
    { key: 'variety', label: '品种', placeholder: '如：奶油生菜', type: 'string' },
    { key: 'sowingMethod', label: '种植方式', placeholder: '如：无土栽培', type: 'string' },
    { key: 'plotNo', label: '地块 / 大棚编号', placeholder: '如：3 号大棚', type: 'string' },
    { key: 'seedSource', label: '种源', placeholder: '如：省农科院蔬菜所', type: 'string' },
    { key: 'plantingArea', label: '种植面积（亩）', placeholder: '如：8.5', type: 'number' },
  ],
  [StageType.AgriculturalInput]: [
    { key: 'inputName', label: '投入品名称', placeholder: '如：生物有机肥', type: 'string' },
    { key: 'dosage', label: '用量', placeholder: '如：40kg/亩', type: 'string' },
    { key: 'usageMethod', label: '施用方式', placeholder: '如：沟施', type: 'string' },
    { key: 'operator', label: '操作人', placeholder: '如：王建国', type: 'string' },
    { key: 'safetyIntervalDays', label: '安全间隔期（天）', placeholder: '如：7', type: 'number' },
  ],
  [StageType.Processing]: [
    { key: 'process', label: '加工工艺', placeholder: '如：清洗、分级、气调包装', type: 'string' },
    { key: 'equipment', label: '关键设备', placeholder: '如：气泡清洗线', type: 'string' },
    { key: 'temperature', label: '加工温度（℃）', placeholder: '如：8', type: 'number' },
    { key: 'durationMinutes', label: '加工时长（分钟）', placeholder: '如：25', type: 'number' },
    { key: 'outputQuantity', label: '产出数量', placeholder: '如：1150kg', type: 'string' },
  ],
  [StageType.Storage]: [
    { key: 'warehouse', label: '仓库名称', placeholder: '如：1 号冷链库', type: 'string' },
    { key: 'temperature', label: '仓储温度（℃）', placeholder: '如：4', type: 'number' },
    { key: 'humidity', label: '相对湿度（%）', placeholder: '如：85', type: 'number' },
    { key: 'inboundAt', label: '入库时间', placeholder: '如：2026-11-20 14:00', type: 'string' },
    { key: 'outboundAt', label: '出库时间', placeholder: '如：2026-11-21 06:30', type: 'string' },
  ],
  [StageType.Logistics]: [
    { key: 'carrier', label: '承运方', placeholder: '如：鲜达冷链物流', type: 'string' },
    { key: 'vehicleNo', label: '车牌号', placeholder: '如：浙A·12345', type: 'string' },
    { key: 'departure', label: '起运地', placeholder: '如：杭州余杭', type: 'string' },
    { key: 'destination', label: '目的地', placeholder: '如：上海浦东', type: 'string' },
    { key: 'transportTemperature', label: '运输温度（℃）', placeholder: '如：4', type: 'number' },
  ],
}

/** 常见业务字段的中文标签，公开页动态渲染 payload 时优先使用 */
export const payloadLabels: Record<string, string> = {
  variety: '品种',
  sowingMethod: '种植方式',
  plotNo: '地块 / 大棚编号',
  seedSource: '种源',
  plantingArea: '种植面积（亩）',
  inputName: '投入品名称',
  dosage: '用量',
  usageMethod: '施用方式',
  operator: '操作人',
  safetyIntervalDays: '安全间隔期（天）',
  process: '加工工艺',
  equipment: '关键设备',
  temperature: '温度（℃）',
  durationMinutes: '加工时长（分钟）',
  outputQuantity: '产出数量',
  warehouse: '仓库名称',
  humidity: '相对湿度（%）',
  inboundAt: '入库时间',
  outboundAt: '出库时间',
  carrier: '承运方',
  vehicleNo: '车牌号',
  departure: '起运地',
  destination: '目的地',
  transportTemperature: '运输温度（℃）',
  note: '备注',
}

export function payloadLabel(key: string): string {
  return payloadLabels[key] ?? key
}

export function stageTemplate(stageType: StageType | undefined): PayloadFieldTemplate[] {
  if (!stageType) {
    return []
  }
  return payloadTemplates[stageType] ?? []
}

export function stageLabel(stageType: StageType | undefined): string {
  return stageTypeOptions.find((item) => item.value === stageType)?.label ?? '环节'
}
