<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:template match="*"><xsl:value-of select="concat(name(), '|', local-name(), '|', namespace-uri(), '|', lang('en'), lang('fr'), lang('EN'), '&#10;')"/><xsl:apply-templates/></xsl:template>
</xsl:stylesheet>
