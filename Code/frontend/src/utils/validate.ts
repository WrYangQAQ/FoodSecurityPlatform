/**
 * 表单与 JSON 校验工具，规则与后端 DataAnnotations / 业务校验保持一致。
 */

export const USERNAME_REGEX = /^[A-Za-z0-9_]{3,50}$/
export const PASSWORD_LETTER_DIGIT = /^(?=.*[A-Za-z])(?=.*\d).{8,128}$/

export function isValidUsername(value: string): boolean {
  return USERNAME_REGEX.test(value)
}

export function isValidPassword(value: string): boolean {
  return PASSWORD_LETTER_DIGIT.test(value)
}

/**
 * 校验环节业务 JSON：必须是对象根类型、可解析、长度不超过 20000。
 */
export function validatePayloadJson(raw: string): string | null {
  const text = raw.trim()
  if (!text) {
    return '请填写环节业务数据'
  }
  if (text.length > 20000) {
    return '环节业务数据不能超过 20000 个字符'
  }
  let parsed: unknown
  try {
    parsed = JSON.parse(text)
  } catch {
    return 'JSON 格式不正确，请检查引号、逗号与括号是否配对'
  }
  if (parsed === null || typeof parsed !== 'object') {
    return 'JSON 根节点必须是对象，例如 { "variety": "奶油生菜" }'
  }
  if (Array.isArray(parsed)) {
    return 'JSON 根节点必须是对象，不能是数组'
  }
  return null
}

/** 格式化 JSON 文本，解析失败返回 null */
export function formatJson(raw: string): string | null {
  try {
    return JSON.stringify(JSON.parse(raw), null, 2)
  } catch {
    return null
  }
}
