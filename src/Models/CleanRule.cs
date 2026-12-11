using System.Collections.Generic;

namespace DiskCleaner.Models
{
    /// <summary>
    /// 一条清理规则：若干路径模式 + 扫描/删除方式。
    /// 路径支持环境变量（%TEMP%）、整段目录通配（*）和 {ROOT}（每个固定盘根目录）。
    /// </summary>
    public class CleanRule
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Category { get; set; }
        public string Description { get; set; }
        public IList<string> Paths { get; set; }

        /// <summary>需要管理员权限才能访问</summary>
        public bool NeedsAdmin { get; set; }

        /// <summary>默认是否勾选</summary>
        public bool DefaultChecked { get; set; }

        /// <summary>高危项：确认框会额外警告</summary>
        public bool Dangerous { get; set; }

        /// <summary>是否递归子目录</summary>
        public bool Recurse { get; set; }

        /// <summary>文件掩码，只匹配根目录下当前层的文件</summary>
        public string FileMask { get; set; }

        /// <summary>用户自己添加的文件夹</summary>
        public bool IsCustom { get; set; }

        public CleanRule()
        {
            Paths = new List<string>();
            Recurse = true;
            FileMask = "*";
            DefaultChecked = true;
        }
    }
}
