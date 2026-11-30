(function (target) {
  'use strict';

  const compoundExtensions = [
    '.tar.gz', '.tar.bz2', '.tar.xz', '.tar.zst', '.tar.lz', '.tar.lz4',
    '.tar.lzma', '.tar.br', '.tar.z', '.nii.gz', '.svg.gz', '.fastq.gz', '.vcf.gz'
  ];

  function withoutExtension(name) {
    const lowerName = name.toLowerCase();
    const compound = compoundExtensions.find(extension =>
      name.length > extension.length && lowerName.endsWith(extension)
    );
    if (compound) return name.slice(0, -compound.length);

    const lastDot = name.lastIndexOf('.');
    if (lastDot <= 0) return name;

    const suffix = name.slice(lastDot + 1);
    if (!/^[a-z\d][a-z\d_+~-]*$/i.test(suffix) || !/[a-z]/i.test(suffix)) return name;
    return name.slice(0, lastDot);
  }

  target.filestNames = { withoutExtension };
})(globalThis);
